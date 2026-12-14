using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>FR-00-03: đặt lại mật khẩu bằng token có thời hạn, không lộ tài khoản, dùng một lần.</summary>
public class PasswordResetServiceTests
{
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakePasswordResetTokenProtector _protector = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 14, 9, 0, 0));

    private PasswordResetService CreateSut() => new(_accounts, _logs, _hasher, _protector, _uow, _clock);

    private Account AddAccount(AccountStatus status = AccountStatus.HoatDong)
    {
        var account = new Account
        {
            Id = 7, FullName = "Nguyễn Văn A", Email = "a@lums.edu.vn", Code = "22300123",
            PasswordHash = _hasher.Hash("old-password"), Role = Role.DocGia, ReaderType = ReaderType.SinhVien,
            Status = status, FailedLoginCount = 5, LockoutEnd = _clock.Now.AddMinutes(10)
        };
        _accounts.Items.Add(account);
        return account;
    }

    [Theory]
    [InlineData("a@lums.edu.vn")]
    [InlineData("22300123")]
    [InlineData("  22300123  ")]
    public async Task RequestResetAsync_ForExistingAccount_ReturnsTokenThatIsValid(string identifier)
    {
        AddAccount();
        var sut = CreateSut();

        var token = await sut.RequestResetAsync(identifier);

        Assert.True(await sut.IsTokenValidAsync(token));
        Assert.Contains(_logs.Items, l => l.AccountId == 7 && l.Action.Contains("Yêu cầu đặt lại mật khẩu"));
    }

    [Theory]
    [InlineData("khong-co@lums.edu.vn")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RequestResetAsync_ForUnknownAccount_ReturnsDecoyTokenWithoutRevealingAnything(string identifier)
    {
        AddAccount();
        var sut = CreateSut();

        var token = await sut.RequestResetAsync(identifier);

        Assert.False(string.IsNullOrEmpty(token));
        Assert.False(await sut.IsTokenValidAsync(token));
        Assert.Empty(_logs.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task RequestResetAsync_DecoyTokenHasSameLengthAsRealToken()
    {
        AddAccount();
        var sut = CreateSut();

        var real = await sut.RequestResetAsync("22300123");
        var decoy = await sut.RequestResetAsync("khong-co@lums.edu.vn");

        Assert.Equal(real.Length, decoy.Length);
    }

    [Theory]
    [InlineData(AccountStatus.Khoa)]
    [InlineData(AccountStatus.ChoXacNhan)]
    public async Task RequestResetAsync_ForInactiveAccount_ReturnsTokenThatCannotBeUsed(AccountStatus status)
    {
        AddAccount(status);
        var sut = CreateSut();

        var token = await sut.RequestResetAsync("22300123");

        Assert.False(await sut.IsTokenValidAsync(token));
    }

    [Fact]
    public async Task ResetPasswordAsync_Valid_HashesPasswordClearsLockoutLogsAndSavesOnce()
    {
        var account = AddAccount();
        var sut = CreateSut();
        var token = await sut.RequestResetAsync("22300123");
        var savesBefore = _uow.SaveCount;

        await sut.ResetPasswordAsync(token, "new-password-1", "new-password-1");

        Assert.Equal(_hasher.Hash("new-password-1"), account.PasswordHash);
        Assert.NotEqual("new-password-1", account.PasswordHash);
        Assert.Equal(0, account.FailedLoginCount);
        Assert.Null(account.LockoutEnd);
        Assert.Equal(savesBefore + 1, _uow.SaveCount);
        Assert.Contains(_logs.Items, l => l.Action.Contains("Đặt lại mật khẩu"));
    }

    [Fact]
    public async Task ResetPasswordAsync_TokenIsSingleUse()
    {
        AddAccount();
        var sut = CreateSut();
        var token = await sut.RequestResetAsync("22300123");
        await sut.ResetPasswordAsync(token, "new-password-1", "new-password-1");

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => sut.ResetPasswordAsync(token, "another-pass-2", "another-pass-2"));

        Assert.Equal(PasswordResetService.InvalidLinkMessage, ex.Message);
        Assert.False(await sut.IsTokenValidAsync(token));
    }

    [Fact]
    public async Task ResetPasswordAsync_AfterTokenExpired_ThrowsAndDoesNotChangePassword()
    {
        var account = AddAccount();
        var sut = CreateSut();
        var token = await sut.RequestResetAsync("22300123");
        var originalHash = account.PasswordHash;

        _clock.Now = _clock.Now.Add(PasswordResetService.TokenLifetime).AddSeconds(1);

        await Assert.ThrowsAsync<DomainException>(
            () => sut.ResetPasswordAsync(token, "new-password-1", "new-password-1"));
        Assert.Equal(originalHash, account.PasswordHash);
    }

    [Fact]
    public async Task IsTokenValidAsync_JustBeforeExpiry_IsStillValid()
    {
        AddAccount();
        var sut = CreateSut();
        var token = await sut.RequestResetAsync("22300123");

        _clock.Now = _clock.Now.Add(PasswordResetService.TokenLifetime);

        Assert.True(await sut.IsTokenValidAsync(token));
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("fake:not|a|token")]
    [InlineData("fake:7|abc|XXXX")]
    [InlineData("fake:-3|999999999999999999|XXXX")]
    public async Task ResetPasswordAsync_WithMalformedToken_ThrowsInvalidLink(string token)
    {
        AddAccount();

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().ResetPasswordAsync(token, "new-password-1", "new-password-1"));

        Assert.Equal(PasswordResetService.InvalidLinkMessage, ex.Message);
    }

    [Fact]
    public async Task ResetPasswordAsync_WhenAccountLockedAfterRequest_Throws()
    {
        var account = AddAccount();
        var sut = CreateSut();
        var token = await sut.RequestResetAsync("22300123");

        account.Status = AccountStatus.Khoa;

        await Assert.ThrowsAsync<DomainException>(
            () => sut.ResetPasswordAsync(token, "new-password-1", "new-password-1"));
    }

    [Theory]
    [InlineData("", "", "mật khẩu mới")]
    [InlineData("short", "short", "ít nhất 8")]
    [InlineData("new-password-1", "different-pass", "không khớp")]
    public async Task ResetPasswordAsync_InvalidPassword_ThrowsKeepsTokenUsableAndDoesNotSave(
        string password, string confirm, string expectedFragment)
    {
        var account = AddAccount();
        var sut = CreateSut();
        var token = await sut.RequestResetAsync("22300123");
        var savesBefore = _uow.SaveCount;
        var originalHash = account.PasswordHash;

        var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ResetPasswordAsync(token, password, confirm));

        Assert.Contains(expectedFragment, ex.Message);
        Assert.Equal(originalHash, account.PasswordHash);
        Assert.Equal(savesBefore, _uow.SaveCount);
        Assert.True(await sut.IsTokenValidAsync(token));
    }
}
