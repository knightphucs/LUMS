
using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

public class ProfileService : IProfileService
{
    private readonly IAccountRepository _accounts;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _uow;
    private readonly IFileStorage _files;
    private readonly ISystemLogRepository? _systemLogs;

    public ProfileService(
        IAccountRepository accounts,
        IPasswordHasher hasher,
        IUnitOfWork uow,
        IFileStorage files,
        ISystemLogRepository? systemLogs = null)
    {
        _accounts = accounts;
        _hasher = hasher;
        _uow = uow;
        _files = files;
        _systemLogs = systemLogs;
    }

    public async Task<ProfileDto> GetAsync(int accountId, CancellationToken ct = default)
    {
        var a = await FindAsync(accountId, ct);

        return new ProfileDto(
            a.Id,
            a.FullName,
            a.Email,
            a.Code,
            a.PhoneNumber,
            a.Role,
            a.ReaderType,
            a.AvatarImage,
            a.CreatedAt);
    }

    public async Task UpdateProfileAsync(
        int accountId,
        UpdateProfileRequest request,
        CancellationToken ct = default)
    {
        var account = await FindAsync(accountId, ct);

        var fullName = request.FullName?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("Vui lòng nhập họ tên.");

        if (string.IsNullOrWhiteSpace(email))
            throw new DomainException("Vui lòng nhập email.");

        if (fullName.Length > 100)
            throw new DomainException("Họ tên không được vượt quá 100 ký tự.");

        if (email.Length > 100)
            throw new DomainException("Email không được vượt quá 100 ký tự.");

        var existing = await _accounts.GetByEmailAsync(email, ct);

        if (existing is not null && existing.Id != accountId)
            throw new DomainException("Email đã được sử dụng bởi tài khoản khác.");

        var phoneNumber = request.PhoneNumber?.Trim();

        if (string.IsNullOrEmpty(phoneNumber))
            phoneNumber = null;

        if (phoneNumber?.Length > 15)
            throw new DomainException("Số điện thoại không được vượt quá 15 ký tự.");

        account.FullName = fullName;
        account.Email = email;
        account.PhoneNumber = phoneNumber;

        _accounts.Update(account);
        await AddSystemLogAsync(
            accountId,
            "Cập nhật thông tin cá nhân",
            "Profile",
            ct);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task ChangePasswordAsync(
        int accountId,
        ChangePasswordRequest request,
        CancellationToken ct = default)
    {
        var account = await FindAsync(accountId, ct);

        if (string.IsNullOrEmpty(request.CurrentPassword))
            throw new DomainException("Vui lòng nhập mật khẩu hiện tại.");

        if (string.IsNullOrEmpty(request.NewPassword))
            throw new DomainException("Vui lòng nhập mật khẩu mới.");

        if (string.IsNullOrEmpty(request.ConfirmNewPassword))
            throw new DomainException("Vui lòng xác nhận mật khẩu mới.");

        if (request.NewPassword.Length < 8)
            throw new DomainException("Mật khẩu phải có ít nhất 8 ký tự.");

        if (!_hasher.Verify(account.PasswordHash, request.CurrentPassword))
            throw new DomainException("Mật khẩu hiện tại không chính xác.");

        if (_hasher.Verify(account.PasswordHash, request.NewPassword))
            throw new DomainException("Mật khẩu mới không được trùng mật khẩu hiện tại.");

        if (!string.Equals(
                request.NewPassword,
                request.ConfirmNewPassword,
                StringComparison.Ordinal))
        {
            throw new DomainException("Mật khẩu xác nhận không khớp.");
        }

        account.PasswordHash = _hasher.Hash(request.NewPassword);

        _accounts.Update(account);
        await AddSystemLogAsync(
            accountId,
            "Đổi mật khẩu",
            "Profile",
            ct);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task<string> UpdateAvatarAsync(
        int accountId,
        ImageUpload image,
        CancellationToken ct = default)
    {
        ImageValidator.Validate(image);
        var account = await FindAsync(accountId, ct);

        var url = await ImageReplacer.ReplaceAsync(
            _files,
            _uow,
            ImageFolders.Avatars,
            account.AvatarImage,
            image,
            remove: false,
            u => account.AvatarImage = u,
            ct);

        return url!;
    }

    public async Task RemoveAvatarAsync(int accountId, CancellationToken ct = default)
    {
        var account = await FindAsync(accountId, ct);

        await ImageReplacer.ReplaceAsync(
            _files,
            _uow,
            ImageFolders.Avatars,
            account.AvatarImage,
            null,
            remove: true,
            u => account.AvatarImage = u,
            ct);
    }

    private async Task AddSystemLogAsync(
        int accountId,
        string action,
        string relatedObject,
        CancellationToken ct)
    {
        if (_systemLogs is null)
            return;

        await _systemLogs.AddAsync(new SystemLog
        {
            AccountId = accountId,
            Action = action,
            RelatedObject = relatedObject,
            Timestamp = DateTime.UtcNow
        }, ct);
    }

    private async Task<Account> FindAsync(int accountId, CancellationToken ct) =>
        await _accounts.GetByIdAsync(accountId, ct)
        ?? throw new NotFoundException("Không tìm thấy tài khoản.");
}
