using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

public class AuthService : IAuthService
{
    private const string InvalidCredentials = "Email/MSSV hoặc mật khẩu không đúng.";

    private readonly IAccountRepository _accounts;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly INotificationRepository _notifications;

    public AuthService(
        IAccountRepository accounts, IPasswordHasher hasher, IUnitOfWork uow, IClock clock,
        INotificationRepository notifications)
    {
        _notifications = notifications;
        _accounts = accounts;
        _hasher = hasher;
        _uow = uow;
        _clock = clock;
    }

    public async Task<LoginResult> LoginAsync(string emailOrCode, string password, CancellationToken ct = default)
    {
        var account = string.IsNullOrWhiteSpace(emailOrCode)
            ? null
            : await _accounts.GetByLoginAsync(emailOrCode.Trim(), ct);

        if (account is null)
        {
            return LoginResult.Fail(InvalidCredentials);
        }

        var now = _clock.Now;

        // Đang trong 15 phút tạm khóa: từ chối, kể cả khi mật khẩu đúng.
        if (account.LockoutEnd is { } lockoutEnd && lockoutEnd > now)
        {
            return LoginResult.LockedOut(MinutesUntil(lockoutEnd, now));
        }

        if (!_hasher.Verify(account.PasswordHash, password))
        {
            return await RegisterFailedAttemptAsync(account, now, ct);
        }

        // Đúng mật khẩu → xóa bộ đếm và mốc khóa đã hết hạn.
        if (account.FailedLoginCount != 0 || account.LockoutEnd is not null)
        {
            account.FailedLoginCount = 0;
            account.LockoutEnd = null;
            await SaveAsync(account, ct);
        }

        return account.Status switch
        {
            AccountStatus.ChoXacNhan => LoginResult.Fail("Tài khoản đang chờ Admin xác nhận."),
            AccountStatus.Khoa => LoginResult.Fail("Tài khoản đã bị khóa. Vui lòng liên hệ thư viện."),
            _ => LoginResult.Success(new AuthenticatedUser(account.Id, account.FullName, account.Code, account.Role, account.AvatarImage))
        };
    }

    public async Task<RegisterResult> RegisterAsync(
    RegisterRequest request,
    CancellationToken ct = default)
{
    if (string.IsNullOrWhiteSpace(request.FullName) ||
        string.IsNullOrWhiteSpace(request.Code) ||
        string.IsNullOrWhiteSpace(request.Email) ||
        string.IsNullOrWhiteSpace(request.Password))
    {
        return RegisterResult.Fail("Vui lòng nhập đầy đủ thông tin.");
    }

    var fullName = request.FullName.Trim();
    var code = request.Code.Trim();
    var email = request.Email.Trim().ToLowerInvariant();

    if (!Enum.IsDefined(typeof(ReaderType), request.ReaderType))
    {
        return RegisterResult.Fail("Loại độc giả không hợp lệ.");
    }

    // Cùng giới hạn với cột trong DB và RegisterViewModel — API cũng đi qua đây nên phải kiểm tra ở service.
    if (fullName.Length > 100 || code.Length > 20 || email.Length > 100)
    {
        return RegisterResult.Fail("Họ tên, mã hoặc email vượt quá độ dài cho phép.");
    }

    if (!System.Net.Mail.MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
    {
        return RegisterResult.Fail("Email không hợp lệ.");
    }

    if (request.Password.Length is < 8 or > 100)
    {
        return RegisterResult.Fail("Mật khẩu phải có từ 8 đến 100 ký tự.");
    }

    // Email và mã dùng chung ô đăng nhập: kiểm tra chéo cả hai cột như AccountService (FR-03-01).
    var (emailTaken, codeTaken) = await _accounts.GetLoginConflictsAsync(email, code, null, ct);
    if (codeTaken)
    {
        return RegisterResult.Fail("Mã sinh viên/nhân viên đã được sử dụng.", isConflict: true);
    }

    if (emailTaken)
    {
        return RegisterResult.Fail("Email đã được sử dụng.", isConflict: true);
    }

    var account = new Account
    {
        FullName = fullName,
        Code = code,
        Email = email,
        PasswordHash = _hasher.Hash(request.Password),
        Role = Role.DocGia,
        ReaderType = request.ReaderType,
        Status = AccountStatus.ChoXacNhan,
        CreatedAt = _clock.Now
    };

    await _accounts.AddAsync(account, ct);
    await NotificationFactory.AddForRolesAsync(
        _accounts, _notifications, NotificationFactory.AdminRoles, NotificationType.TaiKhoanCho,
        $"Tài khoản mới chờ duyệt: {fullName} ({code}).",
        "/Admin/PendingAccounts", _clock.Now, ct: ct);
    await _uow.SaveChangesAsync(ct);

    return RegisterResult.Success();
}
    private async Task<LoginResult> RegisterFailedAttemptAsync(Account account, DateTime now, CancellationToken ct)
    {
        // Lần khóa trước đã hết hạn → bắt đầu đếm lại từ đầu.
        if (account.LockoutEnd is not null)
        {
            account.LockoutEnd = null;
            account.FailedLoginCount = 0;
        }

        account.FailedLoginCount++;

        if (account.FailedLoginCount >= AuthPolicy.MaxFailedAttempts)
        {
            account.FailedLoginCount = 0;
            account.LockoutEnd = now + AuthPolicy.LockoutDuration;
            await SaveAsync(account, ct);
            return LoginResult.LockedOut(MinutesUntil(account.LockoutEnd.Value, now));
        }

        await SaveAsync(account, ct);
        return LoginResult.Fail(InvalidCredentials);
    }

    private async Task SaveAsync(Account account, CancellationToken ct)
    {
        _accounts.UpdateLoginState(account);
        await _uow.SaveChangesAsync(ct);
    }

    private static int MinutesUntil(DateTime end, DateTime now) =>
        Math.Max(1, (int)Math.Ceiling((end - now).TotalMinutes));
}
