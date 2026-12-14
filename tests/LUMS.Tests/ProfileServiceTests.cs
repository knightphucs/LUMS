
using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

public class ProfileServiceTests
{
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeFileStorage _files = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeSystemLogRepository _systemLogs = new();

    private ProfileService CreateSut() =>
        new(_accounts, _hasher, _uow, _files, _systemLogs);

    private Account AddReader(string? avatar = null)
    {
        var account = new Account
        {
            Id = 7,
            FullName = "Nguyễn Văn A",
            Email = "a@lums.edu.vn",
            Code = "SV001",
            PasswordHash = _hasher.Hash("old-password"),
            PhoneNumber = "0901234567",
            Role = Role.DocGia,
            ReaderType = ReaderType.SinhVien,
            Status = AccountStatus.HoatDong,
            CreatedAt = new DateTime(2026, 11, 4),
            AvatarImage = avatar
        };

        _accounts.Items.Add(account);
        return account;
    }

    // =========================
    // Get profile
    // =========================

    [Fact]
    public async Task Get_ReturnsProfile()
    {
        AddReader("/uploads/avatars/a.png");

        var p = await CreateSut().GetAsync(7);

        Assert.Equal("Nguyễn Văn A", p.FullName);
        Assert.Equal("a@lums.edu.vn", p.Email);
        Assert.Equal("SV001", p.Code);
        Assert.Equal("0901234567", p.PhoneNumber);
        Assert.Equal(Role.DocGia, p.Role);
        Assert.Equal(ReaderType.SinhVien, p.ReaderType);
        Assert.Equal("/uploads/avatars/a.png", p.AvatarImage);
        Assert.Equal(new DateTime(2026, 11, 4), p.CreatedAt);
    }

    [Fact]
    public async Task Get_Unknown_ThrowsNotFound()
    {
        var ex = await Assert.ThrowsAsync<NotFoundException>(
            () => CreateSut().GetAsync(404));

        Assert.Equal("Không tìm thấy tài khoản.", ex.Message);
    }

    // =========================
    // Update personal information
    // =========================

    [Fact]
    public async Task UpdateProfile_ValidRequest_UpdatesInformation()
    {
        var account = AddReader();

        var request = new UpdateProfileRequest(
            "  Nguyễn Văn B  ",
            "  B@LUMS.EDU.VN  ",
            " 0912345678 ");

        await CreateSut().UpdateProfileAsync(7, request);

        Assert.Equal("Nguyễn Văn B", account.FullName);
        Assert.Equal("b@lums.edu.vn", account.Email);
        Assert.Equal("0912345678", account.PhoneNumber);

        // Các thông tin không được phép chỉnh sửa phải giữ nguyên.
        Assert.Equal("SV001", account.Code);
        Assert.Equal(Role.DocGia, account.Role);
        Assert.Equal(ReaderType.SinhVien, account.ReaderType);

        Assert.Equal(1, _uow.SaveCount);
        var log = Assert.Single(_systemLogs.Items);
        Assert.Equal(7, log.AccountId);
        Assert.Equal("Cập nhật thông tin cá nhân", log.Action);
        Assert.Equal("Profile", log.RelatedObject);
    }

    [Fact]
    public async Task UpdateProfile_DuplicateEmail_Throws_NoSave()
    {
        AddReader();

        _accounts.Items.Add(new Account
        {
            Id = 8,
            FullName = "Nguyễn Văn B",
            Email = "b@lums.edu.vn",
            Code = "SV002",
            PasswordHash = _hasher.Hash("password"),
            Role = Role.DocGia,
            Status = AccountStatus.HoatDong
        });

        var request = new UpdateProfileRequest(
            "Nguyễn Văn A",
            "b@lums.edu.vn",
            "0901234567");

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().UpdateProfileAsync(7, request));

        Assert.Equal("Email đã được sử dụng bởi tài khoản khác.", ex.Message);
        Assert.Equal("a@lums.edu.vn", _accounts.Items[0].Email);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task UpdateProfile_UnknownAccount_ThrowsNotFound()
    {
        var request = new UpdateProfileRequest(
            "Nguyễn Văn A",
            "a@lums.edu.vn",
            "0901234567");

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateSut().UpdateProfileAsync(404, request));

        Assert.Equal(0, _uow.SaveCount);
    }

    // =========================
    // Change password
    // =========================

    [Fact]
    public async Task ChangePassword_ValidRequest_StoresNewHash()
    {
        var account = AddReader();

        var request = new ChangePasswordRequest(
            "old-password",
            "new-password",
            "new-password");

        await CreateSut().ChangePasswordAsync(7, request);

        Assert.Equal(_hasher.Hash("new-password"), account.PasswordHash);
        Assert.NotEqual("new-password", account.PasswordHash);
        Assert.Equal(1, _uow.SaveCount);
        var log = Assert.Single(_systemLogs.Items);
        Assert.Equal(7, log.AccountId);
        Assert.Equal("Đổi mật khẩu", log.Action);
        Assert.Equal("Profile", log.RelatedObject);
        Assert.DoesNotContain("new-password", log.Action);
        Assert.DoesNotContain("new-password", log.RelatedObject ?? string.Empty);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_Throws_NoSave()
    {
        var account = AddReader();
        var oldHash = account.PasswordHash;

        var request = new ChangePasswordRequest(
            "wrong-password",
            "new-password",
            "new-password");

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().ChangePasswordAsync(7, request));

        Assert.Equal("Mật khẩu hiện tại không chính xác.", ex.Message);
        Assert.Equal(oldHash, account.PasswordHash);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task ChangePassword_ConfirmationMismatch_Throws_NoSave()
    {
        var account = AddReader();
        var oldHash = account.PasswordHash;

        var request = new ChangePasswordRequest(
            "old-password",
            "new-password",
            "different-password");

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().ChangePasswordAsync(7, request));

        Assert.Equal("Mật khẩu xác nhận không khớp.", ex.Message);
        Assert.Equal(oldHash, account.PasswordHash);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task ChangePassword_NewPasswordTooShort_Throws_NoSave()
    {
        var account = AddReader();
        var oldHash = account.PasswordHash;

        var request = new ChangePasswordRequest(
            "old-password",
            "short",
            "short");

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().ChangePasswordAsync(7, request));

        Assert.Equal("Mật khẩu phải có ít nhất 8 ký tự.", ex.Message);
        Assert.Equal(oldHash, account.PasswordHash);
        Assert.Equal(0, _uow.SaveCount);
        Assert.Empty(_systemLogs.Items);
    }

    [Fact]
    public async Task ChangePassword_NewPasswordSameAsCurrent_Throws_NoSave()
    {
        var account = AddReader();
        var oldHash = account.PasswordHash;

        var request = new ChangePasswordRequest(
            "old-password",
            "old-password",
            "old-password");

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().ChangePasswordAsync(7, request));

        Assert.Equal("Mật khẩu mới không được trùng mật khẩu hiện tại.", ex.Message);
        Assert.Equal(oldHash, account.PasswordHash);
        Assert.Equal(0, _uow.SaveCount);
        Assert.Empty(_systemLogs.Items);
    }

    [Fact]
    public async Task ChangePassword_UnknownAccount_ThrowsNotFound()
    {
        var request = new ChangePasswordRequest(
            "old-password",
            "new-password",
            "new-password");

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateSut().ChangePasswordAsync(404, request));

        Assert.Equal(0, _uow.SaveCount);
    }

    // =========================
    // Update avatar
    // =========================

    [Fact]
    public async Task UpdateAvatar_SetsUrl_DeletesOld()
    {
        var account = AddReader("/uploads/avatars/old.jpg");

        var url = await CreateSut().UpdateAvatarAsync(
            7,
            ImageValidatorTests.Upload(ImageValidatorTests.Png));

        Assert.StartsWith("/uploads/avatars/", url);
        Assert.EndsWith(".png", url);
        Assert.Equal(url, account.AvatarImage);
        Assert.Equal(new[] { "/uploads/avatars/old.jpg" }, _files.Deleted);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task UpdateAvatar_InvalidImage_Throws_NoSave()
    {
        var account = AddReader("/uploads/avatars/old.jpg");

        await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().UpdateAvatarAsync(
                7,
                ImageValidatorTests.Upload("GIF89a......"u8.ToArray())));

        Assert.Empty(_files.Saved);
        Assert.Empty(_files.Deleted);
        Assert.Equal(0, _uow.SaveCount);
        Assert.Equal("/uploads/avatars/old.jpg", account.AvatarImage);
    }

    [Fact]
    public async Task UpdateAvatar_Unknown_ThrowsNotFound_NoFile()
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateSut().UpdateAvatarAsync(
                404,
                ImageValidatorTests.Upload(ImageValidatorTests.Png)));

        Assert.Empty(_files.Saved);
    }

    [Fact]
    public async Task UpdateAvatar_SaveChangesFails_DeletesNewFile_KeepsOldFile()
    {
        AddReader("/uploads/avatars/old.jpg");
        _files.Files.Add("/uploads/avatars/old.jpg");
        _uow.ThrowOnSave = new InvalidOperationException("DB lỗi");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateSut().UpdateAvatarAsync(
                7,
                ImageValidatorTests.Upload(ImageValidatorTests.Png)));

        var created = Assert.Single(_files.Saved);
        Assert.Equal(new[] { created }, _files.Deleted);
        Assert.Contains("/uploads/avatars/old.jpg", _files.Files);
    }

    [Fact]
    public async Task RemoveAvatar_ClearsAndDeletesFile()
    {
        var account = AddReader("/uploads/avatars/old.jpg");

        await CreateSut().RemoveAvatarAsync(7);

        Assert.Null(account.AvatarImage);
        Assert.Equal(new[] { "/uploads/avatars/old.jpg" }, _files.Deleted);
    }

    [Fact]
    public async Task RemoveAvatar_NoAvatar_NoDelete()
    {
        AddReader();

        await CreateSut().RemoveAvatarAsync(7);

        Assert.Empty(_files.Deleted);
    }
}
