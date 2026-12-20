using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

public class AccountServiceTests
{
    private const int AdminId = 1;
    private const string InitialPassword = "MatKhauDemo123";
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 14, 14, 0, 0));

    public AccountServiceTests() => AddAccount(AdminId, Role.Admin, AccountStatus.HoatDong);

    private AccountService CreateSut() => new(_accounts, _logs, _hasher, _uow, _clock);

    private Account AddAccount(int id, Role role, AccountStatus status)
    {
        var account = new Account
        {
            Id = id, Role = role, Status = status,
            Code = $"ACC{id}", FullName = $"Tài khoản {id}", Email = $"account{id}@example.test",
            CreatedAt = _clock.Now, PasswordHash = _hasher.Hash(InitialPassword),
            ReaderType = role == Role.DocGia ? ReaderType.GiangVien : null
        };
        _accounts.Items.Add(account);
        return account;
    }

    private static CreateAccountRequest NewAccount() => new()
    {
        FullName = "  Nguyễn Thị Ánh  ", Email = "  ANH@example.test  ", Code = "  SV02  ",
        Role = Role.DocGia, ReaderType = ReaderType.SinhVien, Password = InitialPassword
    };

    private static UpdateAccountRequest Edit(Account account) => new()
    {
        FullName = account.FullName,
        Email = account.Email,
        Code = account.Code,
        Role = account.Role,
        Status = account.Status
    };

    [Fact]
    public async Task SearchAsync_FiltersBothFieldsAndPagesNewestFirst()
    {
        AddAccount(2, Role.DocGia, AccountStatus.ChoXacNhan);
        AddAccount(3, Role.DocGia, AccountStatus.Khoa);
        AddAccount(4, Role.ThuThu, AccountStatus.ChoXacNhan);
        AddAccount(5, Role.DocGia, AccountStatus.ChoXacNhan);

        var page = await CreateSut().SearchAsync(new AccountSearchCriteria
        {
            Role = Role.DocGia, Status = AccountStatus.ChoXacNhan, PageSize = 1
        });

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal(5, Assert.Single(page.Items).Id);
    }

    [Fact]
    public async Task CreateAsync_NormalizesFieldsHashesPasswordAndLogsActorAndTarget()
    {
        var created = await CreateSut().CreateAsync(NewAccount(), AdminId);

        var entity = Assert.Single(_accounts.Items, a => a.Id == created.Id);
        Assert.Equal("Nguyễn Thị Ánh", created.FullName);
        Assert.Equal("anh@example.test", created.Email);
        Assert.Equal("SV02", created.Code);
        Assert.Equal(AccountStatus.HoatDong, created.Status);
        Assert.Equal(ReaderType.SinhVien, created.ReaderType);
        Assert.Equal(_hasher.Hash(InitialPassword), entity.PasswordHash);
        Assert.Equal(_clock.Now, created.CreatedAt);
        var log = Assert.Single(_logs.Items);
        Assert.Equal(AdminId, log.AccountId);
        Assert.Equal($"Account:{created.Id}", log.RelatedObject);
        Assert.DoesNotContain(InitialPassword, log.Action);
    }

    [Fact]
    public async Task CreateAsync_RejectsConflictsAcrossEmailAndCode()
    {
        var existing = AddAccount(2, Role.DocGia, AccountStatus.HoatDong);
        existing.Email = "a2@sv.test";
        var request = NewAccount();
        request.Email = existing.Email.ToUpperInvariant();
        request.Code = existing.Email;

        var ex = await Assert.ThrowsAsync<AccountValidationException>(() => CreateSut().CreateAsync(request, AdminId));

        Assert.Contains(nameof(request.Email), ex.Errors.Keys);
        Assert.Contains(nameof(request.Code), ex.Errors.Keys);
        Assert.Equal(2, _accounts.Items.Count);
        Assert.Empty(_logs.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_RejectsInvalidFieldsBeforeSaving()
    {
        var request = NewAccount();
        request.FullName = new string('x', 101);
        request.Email = "khong-phai-email";
        request.Code = "";
        request.Password = "ngan";
        request.Role = (Role)99;
        request.Status = AccountStatus.ChoXacNhan;

        var ex = await Assert.ThrowsAsync<AccountValidationException>(() => CreateSut().CreateAsync(request, AdminId));

        Assert.Equal(7, ex.Errors.Count);
        Assert.Single(_accounts.Items);
        Assert.Empty(_logs.Items);
    }

    [Fact]
    public async Task UpdateAsync_AssignsRoleAndStatusWithoutChangingPassword()
    {
        var target = AddAccount(2, Role.DocGia, AccountStatus.HoatDong);
        var request = Edit(target);
        request.Role = Role.ThuThu;
        request.Status = AccountStatus.Khoa;

        var account = await CreateSut().UpdateAsync(target.Id, request, AdminId);

        Assert.Equal(Role.ThuThu, account.Role);
        Assert.Equal(AccountStatus.Khoa, account.Status);
        Assert.Null(account.ReaderType);
        Assert.Equal(_hasher.Hash(InitialPassword), target.PasswordHash);
        Assert.Contains("Độc giả → Thủ thư", Assert.Single(_logs.Items).Action);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_PreservesReaderTypeWhenUnspecifiedAndDoesNotLogNoOp()
    {
        var target = AddAccount(2, Role.DocGia, AccountStatus.HoatDong);

        var account = await CreateSut().UpdateAsync(target.Id, Edit(target), AdminId);

        Assert.Equal(ReaderType.GiangVien, account.ReaderType);
        Assert.Empty(_logs.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task AccountManagement_BlocksSelfLockAndOwnAdminDemotionOnAllPaths()
    {
        var admin = Assert.Single(_accounts.Items);
        var request = Edit(admin);
        request.Status = AccountStatus.Khoa;
        var service = CreateSut();

        var lockError = await Assert.ThrowsAsync<AccountValidationException>(() => service.LockAsync(admin.Id, AdminId));
        Assert.Contains(nameof(request.Status), lockError.Errors.Keys);
        await Assert.ThrowsAsync<AccountValidationException>(() => service.UpdateAsync(admin.Id, request, AdminId));

        request.Status = AccountStatus.HoatDong;
        request.Role = Role.ThuThu;
        var roleError = await Assert.ThrowsAsync<AccountValidationException>(() => service.UpdateAsync(admin.Id, request, AdminId));

        Assert.Contains(nameof(request.Role), roleError.Errors.Keys);
        Assert.Equal(Role.Admin, admin.Role);
        Assert.Equal(AccountStatus.HoatDong, admin.Status);
        Assert.Empty(_logs.Items);
    }

    [Fact]
    public async Task ApproveLockAndUnlock_RequireTheExpectedStateAndLogActualChanges()
    {
        var reader = AddAccount(2, Role.DocGia, AccountStatus.ChoXacNhan);
        var service = CreateSut();

        await Assert.ThrowsAsync<DomainException>(() => service.UnlockAsync(reader.Id, AdminId));
        Assert.Equal(AccountStatus.HoatDong, (await service.ApproveAsync(reader.Id, AdminId)).Status);
        await service.ApproveAsync(reader.Id, AdminId);
        Assert.Equal(AccountStatus.Khoa, (await service.LockAsync(reader.Id, AdminId)).Status);
        await Assert.ThrowsAsync<DomainException>(() => service.ApproveAsync(reader.Id, AdminId));
        Assert.Equal(AccountStatus.HoatDong, (await service.UnlockAsync(reader.Id, AdminId)).Status);

        Assert.Equal(new[] { "Duyệt tài khoản #2", "Khóa tài khoản #2", "Mở khóa tài khoản #2" },
            _logs.Items.Select(log => log.Action));
        Assert.Equal(3, _uow.SaveCount);
    }

    [Fact]
    public async Task Mutations_RequireAnActiveAdmin()
    {
        var staff = AddAccount(2, Role.ThuThu, AccountStatus.HoatDong);
        var locked = AddAccount(3, Role.Admin, AccountStatus.Khoa);

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateSut().CreateAsync(NewAccount(), staff.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => CreateSut().LockAsync(staff.Id, locked.Id));
        Assert.Empty(_logs.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    // ===================== ApproveManyAsync (duyệt hàng loạt) =====================

    [Fact]
    public async Task ApproveManyAsync_ApprovesPendingAccountsAndSkipsTheRest()
    {
        var p1 = AddAccount(2, Role.DocGia, AccountStatus.ChoXacNhan);
        var p2 = AddAccount(3, Role.DocGia, AccountStatus.ChoXacNhan);
        var active = AddAccount(4, Role.DocGia, AccountStatus.HoatDong);

        var result = await CreateSut().ApproveManyAsync(new[] { p1.Id, p2.Id, active.Id, 999 }, AdminId);

        Assert.Equal(2, result.Approved);
        Assert.Equal(2, result.Skipped);
        Assert.Equal(AccountStatus.HoatDong, p1.Status);
        Assert.Equal(AccountStatus.HoatDong, p2.Status);
        Assert.Equal(2, _logs.Items.Count(l => l.Action.StartsWith("Duyệt tài khoản")));
    }

    [Fact]
    public async Task ApproveManyAsync_DuplicateIds_CountedOnce()
    {
        var p = AddAccount(2, Role.DocGia, AccountStatus.ChoXacNhan);

        var result = await CreateSut().ApproveManyAsync(new[] { p.Id, p.Id }, AdminId);

        Assert.Equal(1, result.Approved);
        Assert.Equal(0, result.Skipped);
    }

    [Fact]
    public async Task ApproveManyAsync_EmptySelection_Throws()
    {
        await Assert.ThrowsAsync<DomainException>(() => CreateSut().ApproveManyAsync(Array.Empty<int>(), AdminId));
    }

    [Fact]
    public async Task ApproveManyAsync_CallerIsNotActiveAdmin_Throws()
    {
        var p = AddAccount(2, Role.DocGia, AccountStatus.ChoXacNhan);
        var librarian = AddAccount(3, Role.ThuThu, AccountStatus.HoatDong);

        await Assert.ThrowsAnyAsync<Exception>(() => CreateSut().ApproveManyAsync(new[] { p.Id }, librarian.Id));
        Assert.Equal(AccountStatus.ChoXacNhan, p.Status);
    }
}
