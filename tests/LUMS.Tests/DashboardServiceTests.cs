using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>Bảng điều khiển Quản trị viên (FR-03-03): số liệu tổng hợp và biểu đồ mượn 8 tháng.</summary>
public class DashboardServiceTests
{
    private readonly FakeLoanRepository _loans = new();
    private readonly FakeFineRepository _fines = new();
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakePolicyRepository _policies = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 15, 9, 0, 0));

    private DashboardService CreateSut() => new(_loans, _fines, _accounts, _logs, _policies, _clock);

    private static Loan NewLoan(int id, DateTime borrowedAt, DateOnly due, DateOnly? returned = null) => new()
    {
        Id = id,
        CopyId = $"C{id}",
        ReaderId = 1,
        BorrowedAt = borrowedAt,
        DueDate = due,
        ReturnedDate = returned,
        Status = returned is null ? LoanStatus.DangMuon : LoanStatus.DaTra
    };

    [Fact]
    public async Task GetAsync_EmptyDatabase_ReturnsZerosAndEightEmptyMonths()
    {
        var dto = await CreateSut().GetAsync();

        Assert.Equal(0, dto.ActiveLoans);
        Assert.Equal(0, dto.OverdueLoans);
        Assert.Equal(0m, dto.FinesCollectedThisMonth);
        Assert.Equal(0, dto.TotalAccounts);
        Assert.Empty(dto.RecentAccounts);
        Assert.Empty(dto.RecentLogs);

        Assert.Equal(8, dto.MonthlyLoans.Count);
        Assert.All(dto.MonthlyLoans, m => Assert.Equal(0, m.Count));
    }

    [Fact]
    public async Task GetAsync_EmptyDatabase_ChartCoversEightMonthsEndingThisMonthAcrossYearBoundary()
    {
        var dto = await CreateSut().GetAsync();

        // Hôm nay 15/12/2026 → từ 05/2026 đến 12/2026, liên tục và tăng dần.
        Assert.Equal((2026, 5), (dto.MonthlyLoans[0].Year, dto.MonthlyLoans[0].Month));
        Assert.Equal((2026, 12), (dto.MonthlyLoans[^1].Year, dto.MonthlyLoans[^1].Month));

        _clock.Now = new DateTime(2027, 2, 10);
        var next = await CreateSut().GetAsync();
        Assert.Equal((2026, 7), (next.MonthlyLoans[0].Year, next.MonthlyLoans[0].Month));
        Assert.Equal((2027, 2), (next.MonthlyLoans[^1].Year, next.MonthlyLoans[^1].Month));
    }

    [Fact]
    public async Task GetAsync_EmptyDatabase_FallsBackToDefaultPolicy()
    {
        var dto = await CreateSut().GetAsync();

        var expected = PolicyConfiguration.Default;
        Assert.Equal(expected.MaxLoanDays, dto.Policy.MaxLoanDays);
        Assert.Equal(expected.MaxBooksPerReader, dto.Policy.MaxBooksPerReader);
        Assert.Equal(expected.MaxReservations, dto.Policy.MaxReservations);
        Assert.Equal(expected.FinePerDay, dto.Policy.FinePerDay);
    }

    [Fact]
    public async Task GetAsync_CountsActiveAndOverdueLoansOnly()
    {
        var today = _clock.Today;
        _loans.Items.Add(NewLoan(1, _clock.Now.AddDays(-3), today.AddDays(11)));                              // đang mượn
        _loans.Items.Add(NewLoan(2, _clock.Now.AddDays(-20), today.AddDays(-6)));                             // quá hạn
        _loans.Items.Add(NewLoan(3, _clock.Now.AddDays(-30), today.AddDays(-16), today.AddDays(-10)));        // đã trả

        var dto = await CreateSut().GetAsync();

        Assert.Equal(2, dto.ActiveLoans);
        Assert.Equal(1, dto.OverdueLoans);
    }

    [Fact]
    public async Task GetAsync_MonthlyLoans_BucketsByBorrowMonthAndFillsGapsWithZero()
    {
        var today = _clock.Today;
        _loans.Items.Add(NewLoan(1, new DateTime(2026, 12, 2), today));
        _loans.Items.Add(NewLoan(2, new DateTime(2026, 12, 10), today));
        _loans.Items.Add(NewLoan(3, new DateTime(2026, 10, 5), today));
        _loans.Items.Add(NewLoan(4, new DateTime(2026, 4, 30), today)); // ngoài cửa sổ 8 tháng

        var dto = await CreateSut().GetAsync();

        int CountOf(int year, int month) =>
            dto.MonthlyLoans.Single(m => m.Year == year && m.Month == month).Count;

        Assert.Equal(2, CountOf(2026, 12));
        Assert.Equal(0, CountOf(2026, 11));
        Assert.Equal(1, CountOf(2026, 10));
        Assert.DoesNotContain(dto.MonthlyLoans, m => m.Year == 2026 && m.Month == 4);
        Assert.Equal(3, dto.MonthlyLoans.Sum(m => m.Count));
    }

    [Fact]
    public async Task GetAsync_FinesCollected_OnlyPaidFinesInCurrentMonth()
    {
        _fines.Items.Add(new Fine { Id = 1, Amount = 50_000m, PaymentStatus = PaymentStatus.DaThanhToan, PaidAt = new DateTime(2026, 12, 3) });
        _fines.Items.Add(new Fine { Id = 2, Amount = 20_000m, PaymentStatus = PaymentStatus.DaThanhToan, PaidAt = new DateTime(2026, 11, 28) });
        _fines.Items.Add(new Fine { Id = 3, Amount = 90_000m, PaymentStatus = PaymentStatus.ChuaThanhToan, HandledAt = new DateTime(2026, 12, 5) });

        var dto = await CreateSut().GetAsync();

        Assert.Equal(50_000m, dto.FinesCollectedThisMonth);
    }

    [Fact]
    public async Task GetAsync_RecentAccountsAndLogs_AreCappedAndNewestFirst()
    {
        for (var i = 1; i <= 5; i++)
        {
            _accounts.Items.Add(new Account
            {
                Id = i, FullName = $"Người dùng {i}", Role = Role.DocGia, Status = AccountStatus.HoatDong,
                CreatedAt = new DateTime(2026, 12, i)
            });
        }

        var admin = _accounts.Items[0];
        for (var i = 1; i <= 6; i++)
        {
            _logs.Items.Add(new SystemLog
            {
                Id = i, AccountId = admin.Id, Account = admin, Action = $"Hành động {i}",
                Timestamp = new DateTime(2026, 12, 10, i, 0, 0)
            });
        }

        var dto = await CreateSut().GetAsync();

        Assert.Equal(5, dto.TotalAccounts);
        Assert.Equal(3, dto.RecentAccounts.Count);
        Assert.Equal("Người dùng 5", dto.RecentAccounts[0].FullName);
        Assert.Equal(4, dto.RecentLogs.Count);
        Assert.Equal("Hành động 6", dto.RecentLogs[0].Action);
    }

    [Fact]
    public async Task GetAsync_UsesConfiguredPolicyWhenPresent()
    {
        _policies.Items.Add(new PolicyConfiguration
        {
            Id = 1, MaxLoanDays = 21, MaxBooksPerReader = 7, MaxReservations = 2, FinePerDay = 3000m,
            DamageFee = 40_000m, LossFee = 150_000m
        });

        var dto = await CreateSut().GetAsync();

        Assert.Equal(21, dto.Policy.MaxLoanDays);
        Assert.Equal(7, dto.Policy.MaxBooksPerReader);
        Assert.Equal(2, dto.Policy.MaxReservations);
        Assert.Equal(3000m, dto.Policy.FinePerDay);
    }
}
