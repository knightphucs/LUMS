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

    private ProfileService CreateSut() => new(_accounts, _uow, _files);

    private Account AddReader(string? avatar = null)
    {
        var account = new Account
        {
            Id = 7,
            FullName = "Nguyễn Văn A",
            Email = "a@lums.edu.vn",
            Code = "SV001",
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
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().GetAsync(404));
        Assert.Equal("Không tìm thấy tài khoản.", ex.Message);
    }

    [Fact]
    public async Task UpdateAvatar_SetsUrl_DeletesOld()
    {
        var account = AddReader("/uploads/avatars/old.jpg");

        var url = await CreateSut().UpdateAvatarAsync(7, ImageValidatorTests.Upload(ImageValidatorTests.Png));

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
            () => CreateSut().UpdateAvatarAsync(7, ImageValidatorTests.Upload("GIF89a......"u8.ToArray())));

        Assert.Empty(_files.Saved);
        Assert.Empty(_files.Deleted);
        Assert.Equal(0, _uow.SaveCount);
        Assert.Equal("/uploads/avatars/old.jpg", account.AvatarImage);
    }

    [Fact]
    public async Task UpdateAvatar_Unknown_ThrowsNotFound_NoFile()
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateSut().UpdateAvatarAsync(404, ImageValidatorTests.Upload(ImageValidatorTests.Png)));

        Assert.Empty(_files.Saved);
    }

    [Fact]
    public async Task UpdateAvatar_SaveChangesFails_DeletesNewFile_KeepsOldFile()
    {
        AddReader("/uploads/avatars/old.jpg");
        _files.Files.Add("/uploads/avatars/old.jpg");
        _uow.ThrowOnSave = new InvalidOperationException("DB lỗi");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateSut().UpdateAvatarAsync(7, ImageValidatorTests.Upload(ImageValidatorTests.Png)));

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
