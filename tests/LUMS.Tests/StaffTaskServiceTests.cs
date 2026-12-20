using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>Bảng "Việc cần làm hôm nay" của Thủ thư.</summary>
public class StaffTaskServiceTests
{
    private readonly FakeLoanRepository _loans = new();
    private readonly FakeReservationRepository _reservations = new();
    private readonly FakeFineRepository _fines = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 21, 9, 0, 0));

    private StaffTaskService CreateSut()
    {
        var loanService = new LoanService(
            _loans, _reservations, new FakePolicyRepository(), new FakeSystemLogRepository(), new FakeUnitOfWork(),
            _clock, new FakeAccountRepository(), new FakeBookRepository(), _fines, new FakeNotificationRepository());
        return new StaffTaskService(loanService, _reservations, _fines, _clock);
    }

    private static Account Reader(int id) => new() { Id = id, Code = $"R{id}", FullName = $"Độc giả {id}" };

    private void AddLoan(int id, int dueInDays)
    {
        _loans.Items.Add(new Loan
        {
            Id = id, CopyId = $"C{id}", ReaderId = id, Reader = Reader(id),
            BorrowedAt = _clock.Now.AddDays(-20), DueDate = _clock.Today.AddDays(dueInDays),
            Status = dueInDays < 0 ? LoanStatus.QuaHan : LoanStatus.DangMuon,
            Copy = new Copy { Id = $"C{id}", BookTitleId = id, BookTitle = new BookTitle { Id = id, Title = $"Sách {id}" } }
        });
    }

    private void AddReservation(int id, ReservationStatus status, int? holdDays = null) =>
        _reservations.Items.Add(new Reservation
        {
            Id = id, ReaderId = id, Reader = Reader(id), BookTitleId = id, BookTitle = new BookTitle { Id = id, Title = $"Sách {id}" },
            Status = status, ReservedAt = _clock.Now.AddDays(-id),
            HoldUntil = holdDays is { } d ? _clock.Today.AddDays(d) : null
        });

    private void AddFine(int id, PaymentStatus status, decimal amount) =>
        _fines.Items.Add(new Fine
        {
            Id = id, ReaderId = id, Reader = Reader(id), Type = FineType.Hong, Amount = amount,
            HandledAt = _clock.Now.AddDays(-id), PaymentStatus = status
        });

    [Fact]
    public async Task GetAsync_NothingPending_ReturnsEmptyTasks()
    {
        var tasks = await CreateSut().GetAsync();

        Assert.Equal(0, tasks.TotalTasks);
        Assert.Empty(tasks.Overdue);
        Assert.Empty(tasks.Holds);
        Assert.Empty(tasks.Fines);
        Assert.Equal(_clock.Today, tasks.Today);
    }

    [Fact]
    public async Task GetAsync_CountsOverdueLoansAndListsOnlyThose()
    {
        AddLoan(1, dueInDays: -5);
        AddLoan(2, dueInDays: 3);

        var tasks = await CreateSut().GetAsync();

        Assert.Equal(1, tasks.TotalOverdue);
        var item = Assert.Single(tasks.Overdue);
        Assert.Equal("Sách 1", item.BookTitle);
        Assert.Equal(5, item.OverdueDays);
    }

    [Fact]
    public async Task GetAsync_Holds_SortedByDeadlineAndFlagsExpired()
    {
        AddReservation(1, ReservationStatus.SanSangNhanSach, holdDays: 2);
        AddReservation(2, ReservationStatus.SanSangNhanSach, holdDays: -1);
        AddReservation(3, ReservationStatus.DangCho);

        var tasks = await CreateSut().GetAsync();

        Assert.Equal(2, tasks.TotalHoldsToCollect);
        Assert.Equal(1, tasks.HoldsExpired);
        Assert.Equal(1, tasks.TotalWaitingReservations);
        Assert.Equal(new[] { -1, 2 }, tasks.Holds.Select(h => h.DaysLeft));
    }

    [Fact]
    public async Task GetAsync_Fines_CountsUnpaidOnlyAndSumsAmount()
    {
        AddFine(1, PaymentStatus.ChuaThanhToan, 50_000m);
        AddFine(2, PaymentStatus.ChuaThanhToan, 30_000m);
        AddFine(3, PaymentStatus.DaThanhToan, 99_000m);

        var tasks = await CreateSut().GetAsync();

        Assert.Equal(2, tasks.TotalUnpaidFines);
        Assert.Equal(80_000m, tasks.UnpaidFineAmount);
        Assert.Equal(2, tasks.Fines.Count);
    }

    [Fact]
    public async Task GetAsync_LimitsPreviewRowsButKeepsTotals()
    {
        for (var i = 1; i <= StaffTaskService.PreviewRows + 4; i++) AddLoan(i, dueInDays: -i);

        var tasks = await CreateSut().GetAsync();

        Assert.Equal(StaffTaskService.PreviewRows + 4, tasks.TotalOverdue);
        Assert.Equal(StaffTaskService.PreviewRows, tasks.Overdue.Count);
    }
}
