using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>
/// FR-00-03: đặt lại mật khẩu bằng token không trạng thái (không đổi schema). Token = "id|hạn|dấu vân tay" được ký/mã hóa;
/// dấu vân tay là băm của mật khẩu hiện tại nên token chỉ dùng được một lần (đổi mật khẩu xong là token cũ vô hiệu).
/// </summary>
public class PasswordResetService : IPasswordResetService
{
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(30);
    public const int MinPasswordLength = 8;
    public const string InvalidLinkMessage = "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.";

    private readonly IAccountRepository _accounts;
    private readonly ISystemLogRepository _systemLogs;
    private readonly IPasswordHasher _hasher;
    private readonly IPasswordResetTokenProtector _protector;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;

    public PasswordResetService(
        IAccountRepository accounts, ISystemLogRepository systemLogs, IPasswordHasher hasher,
        IPasswordResetTokenProtector protector, IUnitOfWork uow, IClock clock)
    {
        _accounts = accounts;
        _systemLogs = systemLogs;
        _hasher = hasher;
        _protector = protector;
        _uow = uow;
        _clock = clock;
    }

    public async Task<string> RequestResetAsync(string identifier, CancellationToken ct = default)
    {
        var expires = _clock.Now.Add(TokenLifetime);
        var account = string.IsNullOrWhiteSpace(identifier)
            ? null
            : await _accounts.GetByLoginAsync(identifier.Trim(), ct);

        if (account is null || account.Status != AccountStatus.HoatDong)
        {
            // Token giả có cùng hình dạng và độ dài với token thật nhưng không bao giờ qua được bước kiểm tra (id 0 không tồn tại).
            return _protector.Protect(BuildPayload(0, expires, Fingerprint("decoy")));
        }

        await AddLogAsync(account.Id, "Yêu cầu đặt lại mật khẩu", ct);
        await _uow.SaveChangesAsync(ct);
        return _protector.Protect(BuildPayload(account.Id, expires, Fingerprint(account.PasswordHash)));
    }

    public async Task<bool> IsTokenValidAsync(string token, CancellationToken ct = default) =>
        await ResolveAsync(token, ct) is not null;

    public async Task ResetPasswordAsync(
        string token, string newPassword, string confirmPassword, CancellationToken ct = default)
    {
        var account = await ResolveAsync(token, ct) ?? throw new DomainException(InvalidLinkMessage);

        if (string.IsNullOrEmpty(newPassword))
            throw new DomainException("Vui lòng nhập mật khẩu mới.");
        if (newPassword.Length < MinPasswordLength)
            throw new DomainException($"Mật khẩu phải có ít nhất {MinPasswordLength} ký tự.");
        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
            throw new DomainException("Mật khẩu xác nhận không khớp.");

        account.PasswordHash = _hasher.Hash(newPassword);
        // Quên mật khẩu thường đi kèm nhập sai nhiều lần: mở lại đăng nhập ngay sau khi đặt lại thành công.
        account.FailedLoginCount = 0;
        account.LockoutEnd = null;

        await AddLogAsync(account.Id, "Đặt lại mật khẩu qua liên kết quên mật khẩu", ct);
        await _uow.SaveChangesAsync(ct);
    }

    /// <summary>Giải mã token và đối chiếu hạn, tài khoản, trạng thái, dấu vân tay; sai chỗ nào cũng trả null.</summary>
    private async Task<Account?> ResolveAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || _protector.Unprotect(token) is not { } payload)
            return null;

        var parts = payload.Split('|');
        if (parts.Length != 3
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || id <= 0)
            return null;

        if (_clock.Now.Ticks > ticks)
            return null;

        var account = await _accounts.GetByIdAsync(id, ct);
        if (account is null || account.Status != AccountStatus.HoatDong)
            return null;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(parts[2]), Encoding.UTF8.GetBytes(Fingerprint(account.PasswordHash)))
            ? account
            : null;
    }

    private static string BuildPayload(int accountId, DateTime expires, string fingerprint) =>
        string.Join('|', accountId.ToString(CultureInfo.InvariantCulture),
            expires.Ticks.ToString(CultureInfo.InvariantCulture), fingerprint);

    private static string Fingerprint(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)))[..16];

    private Task AddLogAsync(int accountId, string action, CancellationToken ct) =>
        _systemLogs.AddAsync(new SystemLog
        {
            AccountId = accountId,
            Action = action,
            RelatedObject = "PasswordReset",
            Timestamp = _clock.Now
        }, ct);
}
