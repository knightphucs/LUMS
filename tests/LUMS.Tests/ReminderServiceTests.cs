using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

public class ReminderServiceTests
{
    private readonly FakeLoanRepository _loans = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakePolicyRepository _policies = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 21, 9, 0, 0));
    private int _nextId = 1;

    public ReminderServiceTests() =>
        _policies.Items.Add(new PolicyConfiguration { MaxLoanDays = 14, MaxBooksPerReader = 5, FinePerDay = 5000 });

    private ReminderService CreateSut() => new(_loans, _notifications, _policies, _uow, _clock, _accounts);

    private Loan AddLoan(int dueInDays, int readerId = 10, AccountStatus status = AccountStatus.HoatDong, bool returned = false)
    {
        var id = _nextId++;
        var loan = new Loan
        {
            Id = id,
            CopyId = $"LUMS-X-{id:000}",
            Copy = new Copy { Id = $"LUMS-X-{id:000}", BookTitle = new BookTitle { Id = id, Title = $"Sách {id}" } },
            ReaderId = readerId,
            Reader = new Account { Id = readerId, Code = $"R{readerId}", Status = status },
            BorrowedAt = _clock.Now.AddDays(dueInDays - 14),
            DueDate = _clock.Today.AddDays(dueInDays),
            Status = LoanStatus.DangMuon
        };
        if (returned)
        {
            loan.Status = LoanStatus.DaTra;
            loan.ReturnedDate = _clock.Today;
        }

        _loans.Items.Add(loan);
        return loan;
    }

    [Theory]
    [InlineData(0, "hôm nay")]
    [InlineData(1, "ngày mai")]
    [InlineData(2, "ngày 23/12/2026")]
    public async Task SendDueRemindersAsync_DueWithinTwoDays_NotifiesWithFriendlyDate(int dueInDays, string expected)
    {
        AddLoan(dueInDays);

        var sent = await CreateSut().SendDueRemindersAsync();

        Assert.Equal(1, sent);
        var n = Assert.Single(_notifications.Items);
        Assert.Equal(NotificationType.SapDenHan, n.Type);
        Assert.Equal(10, n.AccountId);
        Assert.Contains(expected, n.Message);
        Assert.Equal(NotificationFactory.LoansUrl, n.Url);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task SendDueRemindersAsync_DueLater_IsNotNotified()
    {
        AddLoan(ReminderService.DueSoonDays + 1);

        Assert.Equal(0, await CreateSut().SendDueRemindersAsync());
        Assert.Empty(_notifications.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task SendDueRemindersAsync_Overdue_NotifiesWithDaysAndAccruedFine()
    {
        AddLoan(-3);

        await CreateSut().SendDueRemindersAsync();

        var n = Assert.Single(_notifications.Items);
        Assert.Equal(NotificationType.QuaHan, n.Type);
        Assert.Contains("quá hạn 3 ngày", n.Message);
        Assert.Contains("15.000đ", n.Message);
    }

    [Fact]
    public async Task SendDueRemindersAsync_RunTwice_DoesNotRepeat()
    {
        AddLoan(1);
        AddLoan(-2, readerId: 11);
        var sut = CreateSut();

        Assert.Equal(2, await sut.SendDueRemindersAsync());
        Assert.Equal(0, await sut.SendDueRemindersAsync());
        Assert.Equal(2, _notifications.Items.Count);
    }

    [Fact]
    public async Task SendDueRemindersAsync_RenewedLoan_IsRemindedAgainForNewDueDate()
    {
        var loan = AddLoan(1);
        var sut = CreateSut();
        await sut.SendDueRemindersAsync();

        loan.DueDate = _clock.Today.AddDays(15); // gia hạn
        _clock.Now = _clock.Now.AddDays(14);       // đến sát hạn mới
        await sut.SendDueRemindersAsync();

        Assert.Equal(2, _notifications.Items.Count(n => n.Type == NotificationType.SapDenHan));
    }

    [Fact]
    public async Task SendDueRemindersAsync_SkipsReturnedLoansAndInactiveReaders()
    {
        AddLoan(1, returned: true);
        AddLoan(1, readerId: 12, status: AccountStatus.Khoa);

        Assert.Equal(0, await CreateSut().SendDueRemindersAsync());
    }

    [Fact]
    public async Task SendDueRemindersAsync_Overdue_SendsDailySummaryToStaffOnce()
    {
        _accounts.Items.Add(new Account { Id = 1, Role = Role.Admin, Status = AccountStatus.HoatDong });
        _accounts.Items.Add(new Account { Id = 2, Role = Role.ThuThu, Status = AccountStatus.HoatDong });
        _accounts.Items.Add(new Account { Id = 3, Role = Role.ThuThu, Status = AccountStatus.Khoa });
        AddLoan(-3);

        await CreateSut().SendDueRemindersAsync();
        await CreateSut().SendDueRemindersAsync();

        var summaries = _notifications.Items.Where(n => n.Type == NotificationType.TongHopQuaHan).ToList();
        Assert.Equal(new[] { 1, 2 }, summaries.Select(n => n.AccountId).OrderBy(i => i));
        Assert.All(summaries, n => Assert.Contains("1 khoản mượn quá hạn", n.Message));
    }

    [Fact]
    public async Task SendDueRemindersAsync_NoOverdue_DoesNotNotifyStaff()
    {
        _accounts.Items.Add(new Account { Id = 1, Role = Role.Admin, Status = AccountStatus.HoatDong });
        AddLoan(1);

        await CreateSut().SendDueRemindersAsync();

        Assert.DoesNotContain(_notifications.Items, n => n.Type == NotificationType.TongHopQuaHan);
    }
}
