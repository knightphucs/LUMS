using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

public class AuthServiceTests
{
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock =
        new(new DateTime(2026, 11, 29, 9, 0, 0));

    private AuthService CreateSut()
    {
        return new AuthService(_accounts, _hasher, _uow, _clock, _notifications);
    }

    private Account AddAccount(
        int id = 1,
        string email = "student@lums.edu.vn",
        string code = "22500001",
        string password = "Correct@123",
        Role role = Role.DocGia,
        AccountStatus status = AccountStatus.HoatDong)
    {
        var account = new Account
        {
            Id = id,
            FullName = "Nguyen Van A",
            Email = email,
            Code = code,
            PasswordHash = _hasher.Hash(password),
            Role = role,
            Status = status,
            CreatedAt = _clock.Now
        };

        _accounts.Items.Add(account);
        return account;
    }

    // ---------- Đăng nhập bằng Email / MSSV / mã nhân viên ----------

    [Theory]
    [InlineData("student@lums.edu.vn")]
    [InlineData("22500001")]
    public async Task Login_ValidEmailOrStudentCode_ReturnsSuccess(
        string login)
    {
        AddAccount();

        var result = await CreateSut().LoginAsync(login, "Correct@123");

        Assert.True(result.Succeeded);
        Assert.NotNull(result.User);
        Assert.Equal(1, result.User.Id);
        Assert.Equal(Role.DocGia, result.User.Role);
        Assert.Null(result.Error);
    }

    [Fact]
    public async Task Login_ValidStaffCode_ReturnsSuccess()
    {
        AddAccount(
            email: "librarian@lums.edu.vn",
            code: "NV001",
            role: Role.ThuThu);

        var result = await CreateSut().LoginAsync("NV001", "Correct@123");

        Assert.True(result.Succeeded);
        Assert.NotNull(result.User);
        Assert.Equal(Role.ThuThu, result.User.Role);
    }

    [Fact]
    public async Task Login_ValidAdminAccount_ReturnsAdminRole()
    {
        AddAccount(
            email: "admin@lums.edu.vn",
            code: "ADMIN01",
            role: Role.Admin);

        var result = await CreateSut().LoginAsync(
            "admin@lums.edu.vn",
            "Correct@123");

        Assert.True(result.Succeeded);
        Assert.Equal(Role.Admin, result.User!.Role);
    }

    [Fact]
    public async Task Login_TrimmedLoginValue_ReturnsSuccess()
    {
        AddAccount();

        var result = await CreateSut().LoginAsync(
            "  student@lums.edu.vn  ",
            "Correct@123");

        Assert.True(result.Succeeded);
    }

    // ---------- Thông tin đăng nhập không hợp lệ ----------

    [Fact]
    public async Task Login_WrongPassword_ReturnsFailureAndIncrementsCount()
    {
        var account = AddAccount();

        var result = await CreateSut().LoginAsync(
            "student@lums.edu.vn",
            "WrongPassword");

        Assert.False(result.Succeeded);
        Assert.Null(result.User);
        Assert.False(result.IsLockedOut);
        Assert.Equal(1, account.FailedLoginCount);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task Login_UnknownAccount_ReturnsFailureWithoutSaving()
    {
        var result = await CreateSut().LoginAsync(
            "unknown@lums.edu.vn",
            "Correct@123");

        Assert.False(result.Succeeded);
        Assert.Null(result.User);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task Login_EmptyLogin_ReturnsFailureWithoutSaving()
    {
        var result = await CreateSut().LoginAsync("", "Correct@123");

        Assert.False(result.Succeeded);
        Assert.Equal(0, _uow.SaveCount);
    }

    // ---------- Trạng thái tài khoản ----------

    [Fact]
    public async Task Login_PendingAccount_ReturnsFailure()
    {
        AddAccount(status: AccountStatus.ChoXacNhan);

        var result = await CreateSut().LoginAsync(
            "student@lums.edu.vn",
            "Correct@123");

        Assert.False(result.Succeeded);
        Assert.Null(result.User);
        Assert.Contains("chờ Admin xác nhận", result.Error);
    }

    [Fact]
    public async Task Login_DisabledAccount_ReturnsFailure()
    {
        AddAccount(status: AccountStatus.Khoa);

        var result = await CreateSut().LoginAsync(
            "student@lums.edu.vn",
            "Correct@123");

        Assert.False(result.Succeeded);
        Assert.Null(result.User);
        Assert.Contains("đã bị khóa", result.Error);
    }

    // ---------- Cơ chế tạm khóa sau 5 lần sai ----------

    [Fact]
    public async Task Login_FiveWrongAttempts_LocksAccountFor15Minutes()
    {
        var account = AddAccount();

        LoginResult? result = null;

        for (var i = 0; i < AuthPolicy.MaxFailedAttempts; i++)
        {
            result = await CreateSut().LoginAsync(
                "student@lums.edu.vn",
                "WrongPassword");
        }

        Assert.NotNull(result);
        Assert.False(result.Succeeded);
        Assert.True(result.IsLockedOut);
        Assert.Equal(15, result.LockoutMinutesRemaining);

        Assert.Equal(0, account.FailedLoginCount);
        Assert.Equal(_clock.Now.AddMinutes(15), account.LockoutEnd);
        Assert.Equal(5, _uow.SaveCount);
    }

    [Fact]
    public async Task Login_DuringLockout_EvenCorrectPassword_IsRejected()
    {
        var account = AddAccount();

        account.LockoutEnd = _clock.Now.AddMinutes(15);

        var result = await CreateSut().LoginAsync(
            "student@lums.edu.vn",
            "Correct@123");

        Assert.False(result.Succeeded);
        Assert.True(result.IsLockedOut);
        Assert.Null(result.User);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task Login_After15Minutes_CorrectPassword_SucceedsAndUnlocks()
    {
        var account = AddAccount();

        account.FailedLoginCount = 0;
        account.LockoutEnd = _clock.Now.AddMinutes(15);

        _clock.Now = _clock.Now.AddMinutes(15);

        var result = await CreateSut().LoginAsync(
            "student@lums.edu.vn",
            "Correct@123");

        Assert.True(result.Succeeded);
        Assert.Null(account.LockoutEnd);
        Assert.Equal(0, account.FailedLoginCount);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task Login_AfterLockoutExpired_WrongPassword_StartsNewCount()
    {
        var account = AddAccount();

        account.FailedLoginCount = 0;
        account.LockoutEnd = _clock.Now.AddMinutes(15);

        _clock.Now = _clock.Now.AddMinutes(16);

        var result = await CreateSut().LoginAsync(
            "student@lums.edu.vn",
            "WrongPassword");

        Assert.False(result.Succeeded);
        Assert.False(result.IsLockedOut);
        Assert.Equal(1, account.FailedLoginCount);
        Assert.Null(account.LockoutEnd);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task Login_SuccessAfterPreviousFailures_ResetsFailedCount()
    {
        var account = AddAccount();
        account.FailedLoginCount = 3;

        var result = await CreateSut().LoginAsync(
            "student@lums.edu.vn",
            "Correct@123");

        Assert.True(result.Succeeded);
        Assert.Equal(0, account.FailedLoginCount);
        Assert.Null(account.LockoutEnd);
        Assert.Equal(1, _uow.SaveCount);
    }

    // ---------- Ảnh đại diện ----------

    [Fact]
    public async Task Login_ReturnsAvatarImage()
    {
        var account = AddAccount();
        account.AvatarImage = "/uploads/avatars/a.png";

        var result = await CreateSut().LoginAsync("student@lums.edu.vn", "Correct@123");

        Assert.Equal("/uploads/avatars/a.png", result.User!.AvatarImage);
    }

    [Fact]
    public async Task Register_NotifiesActiveAdminsOnly()
    {
        AddAccount(id: 1, email: "admin@lums.edu.vn", code: "AD01", role: Role.Admin);
        AddAccount(id: 2, email: "lib@lums.edu.vn", code: "TT01", role: Role.ThuThu);
        AddAccount(id: 3, email: "admin2@lums.edu.vn", code: "AD02", role: Role.Admin, status: AccountStatus.Khoa);

        await CreateSut().RegisterAsync(new RegisterRequest(
            "Nguyen Van B", "22500099", "b@example.com", "NewPassword@123", ReaderType.SinhVien));

        var n = Assert.Single(_notifications.Items);
        Assert.Equal(1, n.AccountId);
        Assert.Equal(NotificationType.TaiKhoanCho, n.Type);
        Assert.Contains("22500099", n.Message);
    }

    [Fact]
public async Task Register_ValidRequest_CreatesPendingReaderAccount()
{
    var request = new RegisterRequest(
        " Nguyen Van B ",
        "22500099",
        "newstudent@example.com",
        "NewPassword@123",
        ReaderType.SinhVien);

    var result = await CreateSut().RegisterAsync(request);

    Assert.True(result.Succeeded);
    Assert.Null(result.Error);

    var account = Assert.Single(_accounts.Items);
    Assert.Equal("Nguyen Van B", account.FullName);
    Assert.Equal("22500099", account.Code);
    Assert.Equal("newstudent@example.com", account.Email);
    Assert.Equal(Role.DocGia, account.Role);
    Assert.Equal(ReaderType.SinhVien, account.ReaderType);
    Assert.Equal(AccountStatus.ChoXacNhan, account.Status);
    Assert.NotEqual("NewPassword@123", account.PasswordHash);
    Assert.Equal(_clock.Now, account.CreatedAt);
    Assert.Equal(1, _uow.SaveCount);
}

[Fact]
public async Task Register_DuplicateCode_ReturnsFailure()
{
    AddAccount();

    var request = new RegisterRequest(
        "Nguyen Van B",
        "22500001",
        "another@example.com",
        "NewPassword@123",
        ReaderType.SinhVien);

    var result = await CreateSut().RegisterAsync(request);

    Assert.False(result.Succeeded);
    Assert.Contains("Mã", result.Error);
    Assert.Single(_accounts.Items);
    Assert.Equal(0, _uow.SaveCount);
}

[Fact]
public async Task Register_DuplicateEmail_ReturnsFailure()
{
    AddAccount();

    var request = new RegisterRequest(
        "Nguyen Van B",
        "22500099",
        "student@lums.edu.vn",
        "NewPassword@123",
        ReaderType.SinhVien);

    var result = await CreateSut().RegisterAsync(request);

    Assert.False(result.Succeeded);
    Assert.Contains("Email", result.Error);
    Assert.Single(_accounts.Items);
    Assert.Equal(0, _uow.SaveCount);
}

[Fact]
public async Task Register_CodeEqualsExistingEmail_ReturnsFailure()
{
    AddAccount();

    // Mã đăng ký trùng email của tài khoản khác → hai giá trị sẽ gây nhập nhằng ở ô đăng nhập.
    var request = new RegisterRequest(
        "Nguyen Van B",
        "student@lums.edu.vn",
        "another@example.com",
        "NewPassword@123",
        ReaderType.SinhVien);

    var result = await CreateSut().RegisterAsync(request);

    Assert.False(result.Succeeded);
    Assert.Contains("Mã", result.Error);
    Assert.Single(_accounts.Items);
    Assert.Equal(0, _uow.SaveCount);
}

[Fact]
public async Task Register_EmailEqualsExistingCode_ReturnsFailure()
{
    AddAccount();

    var request = new RegisterRequest(
        "Nguyen Van B",
        "22500099",
        "22500001",
        "NewPassword@123",
        ReaderType.SinhVien);

    var result = await CreateSut().RegisterAsync(request);

    Assert.False(result.Succeeded);
    Assert.Contains("Email", result.Error);
    Assert.Single(_accounts.Items);
    Assert.Equal(0, _uow.SaveCount);
}

[Fact]
public async Task Register_DuplicateCode_IsMarkedAsConflict()
{
    AddAccount();

    var result = await CreateSut().RegisterAsync(
        new RegisterRequest("Nguyen Van B", "22500001", "another@example.com", "NewPassword@123", ReaderType.SinhVien));

    Assert.False(result.Succeeded);
    Assert.True(result.IsConflict);
}

[Theory]
[InlineData("short", "Mật khẩu")]                       // dưới 8 ký tự
[InlineData("NewPassword@123", "Email")]                // email sai định dạng (xem email bên dưới)
public async Task Register_InvalidData_ReturnsNonConflictFailure(string password, string expected)
{
    var email = expected == "Email" ? "khong-phai-email" : "ok@example.com";

    var result = await CreateSut().RegisterAsync(
        new RegisterRequest("Nguyen Van B", "22500099", email, password, ReaderType.SinhVien));

    Assert.False(result.Succeeded);
    Assert.False(result.IsConflict);
    Assert.Contains(expected, result.Error);
    Assert.Empty(_accounts.Items);
    Assert.Equal(0, _uow.SaveCount);
}

[Fact]
public async Task Register_CodeLongerThanColumn_ReturnsFailure()
{
    var result = await CreateSut().RegisterAsync(
        new RegisterRequest("Nguyen Van B", new string('1', 21), "ok@example.com", "NewPassword@123", ReaderType.SinhVien));

    Assert.False(result.Succeeded);
    Assert.False(result.IsConflict);
    Assert.Empty(_accounts.Items);
}

[Fact]
public async Task Register_MissingInformation_ReturnsFailure()
{
    var request = new RegisterRequest(
        "",
        "22500099",
        "newstudent@example.com",
        "NewPassword@123",
        ReaderType.SinhVien);

    var result = await CreateSut().RegisterAsync(request);

    Assert.False(result.Succeeded);
    Assert.Empty(_accounts.Items);
    Assert.Equal(0, _uow.SaveCount);
}
}
