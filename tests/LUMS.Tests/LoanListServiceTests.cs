using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>Danh sách khoản mượn của Thủ thư (đích điều hướng từ Dashboard) và lịch sử mượn của Độc giả (FR-01-03).</summary>
public class LoanListServiceTests
{
    private const int ReaderId = 10;
    private const int OtherReaderId = 20;

    private readonly FakeLoanRepository _loans = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 14, 9, 0, 0));

    private LoanService CreateSut() =>
        new(_loans, new FakeReservationRepository(), new FakePolicyRepository(), new FakeSystemLogRepository(),
            new FakeUnitOfWork(), _clock, new FakeAccountRepository(), new FakeBookRepository(), new FakeFineRepository(),
            new FakeNotificationRepository());

    private Loan AddLoan(
        int id, int readerId, string title, DateTime borrowedAt, int dueInDays, bool returned = false,
        string readerName = "Nguyễn Văn A", string readerCode = "22300123")
    {
        var loan = new Loan
        {
            Id = id,
            CopyId = $"LUMS-{id:000}",
            ReaderId = readerId,
            Reader = new Account { Id = readerId, FullName = readerName, Code = readerCode },
            BorrowedAt = borrowedAt,
            DueDate = _clock.Today.AddDays(dueInDays),
            ReturnedDate = returned ? _clock.Today : null,
            Status = returned ? LoanStatus.DaTra : dueInDays < 0 ? LoanStatus.QuaHan : LoanStatus.DangMuon,
            Copy = new Copy
            {
                Id = $"LUMS-{id:000}",
                BookTitleId = id,
                BookTitle = new BookTitle { Id = id, Title = title }
            }
        };
        _loans.Items.Add(loan);
        return loan;
    }

    // ===================== SearchLoansAsync =====================

    [Fact]
    public async Task SearchLoans_DangMuon_ReturnsEveryUnreturnedLoanIncludingOverdue()
    {
        AddLoan(1, ReaderId, "Sách A", _clock.Now.AddDays(-5), dueInDays: 9);
        AddLoan(2, ReaderId, "Sách B", _clock.Now.AddDays(-20), dueInDays: -6);
        AddLoan(3, ReaderId, "Sách C", _clock.Now.AddDays(-20), dueInDays: -6, returned: true);

        var page = await CreateSut().SearchLoansAsync(new LoanListCriteria { Status = LoanListStatus.DangMuon });

        Assert.Equal(new[] { 1, 2 }, page.Items.Select(l => l.Id).OrderBy(i => i));
    }

    [Fact]
    public async Task SearchLoans_QuaHan_ReturnsOnlyOverdueWithOverdueDays()
    {
        AddLoan(1, ReaderId, "Sách A", _clock.Now.AddDays(-5), dueInDays: 9);
        AddLoan(2, ReaderId, "Sách B", _clock.Now.AddDays(-20), dueInDays: -6);

        var page = await CreateSut().SearchLoansAsync(new LoanListCriteria { Status = LoanListStatus.QuaHan });

        var item = Assert.Single(page.Items);
        Assert.Equal(2, item.Id);
        Assert.Equal(6, item.OverdueDays);
    }

    [Fact]
    public async Task SearchLoans_DaTra_ReturnsReturnedLoansWithZeroOverdueDays()
    {
        AddLoan(1, ReaderId, "Sách A", _clock.Now.AddDays(-5), dueInDays: 9);
        AddLoan(2, ReaderId, "Sách B", _clock.Now.AddDays(-20), dueInDays: -6, returned: true);

        var page = await CreateSut().SearchLoansAsync(new LoanListCriteria { Status = LoanListStatus.DaTra });

        var item = Assert.Single(page.Items);
        Assert.Equal(2, item.Id);
        Assert.Equal(0, item.OverdueDays);
    }

    [Fact]
    public async Task SearchLoans_FiltersByBorrowMonth_ForDashboardChartClick()
    {
        AddLoan(1, ReaderId, "Sách A", new DateTime(2026, 11, 5), dueInDays: 1);
        AddLoan(2, ReaderId, "Sách B", new DateTime(2026, 12, 2), dueInDays: 1);
        AddLoan(3, ReaderId, "Sách C", new DateTime(2025, 12, 2), dueInDays: 1);

        var page = await CreateSut().SearchLoansAsync(new LoanListCriteria { Year = 2026, Month = 12 });

        Assert.Equal(2, Assert.Single(page.Items).Id);
    }

    [Fact]
    public async Task SearchLoans_KeywordMatchesBookReaderNameOrCode()
    {
        AddLoan(1, ReaderId, "Lập trình C#", _clock.Now, dueInDays: 5);
        AddLoan(2, OtherReaderId, "Cơ sở dữ liệu", _clock.Now, dueInDays: 5, readerName: "Trần Thị B", readerCode: "22300456");

        var sut = CreateSut();
        Assert.Equal(1, Assert.Single((await sut.SearchLoansAsync(new LoanListCriteria { Keyword = "c#" })).Items).Id);
        Assert.Equal(2, Assert.Single((await sut.SearchLoansAsync(new LoanListCriteria { Keyword = " Trần " })).Items).Id);
        Assert.Equal(2, Assert.Single((await sut.SearchLoansAsync(new LoanListCriteria { Keyword = "22300456" })).Items).Id);
    }

    [Fact]
    public async Task SearchLoans_Paginates_NewestFirst()
    {
        for (var i = 1; i <= 5; i++)
        {
            AddLoan(i, ReaderId, $"Sách {i}", _clock.Now.AddDays(-i), dueInDays: 5);
        }

        var page = await CreateSut().SearchLoansAsync(new LoanListCriteria { Page = 2, PageSize = 2 });

        Assert.Equal(5, page.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(new[] { 3, 4 }, page.Items.Select(l => l.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task SearchLoans_InvalidMonth_ThrowsDomainException(int month) =>
        await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().SearchLoansAsync(new LoanListCriteria { Month = month }));

    [Fact]
    public async Task SearchLoans_UndefinedStatus_ThrowsDomainException() =>
        await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().SearchLoansAsync(new LoanListCriteria { Status = (LoanListStatus)99 }));

    // ===================== GetHistoryAsync =====================

    [Fact]
    public async Task GetHistory_ReturnsOnlyTheReadersLoans_ReturnedAndActive_NewestFirst()
    {
        AddLoan(1, ReaderId, "Sách cũ", _clock.Now.AddDays(-40), dueInDays: -26, returned: true);
        AddLoan(2, ReaderId, "Sách đang mượn", _clock.Now.AddDays(-3), dueInDays: 11);
        AddLoan(3, OtherReaderId, "Sách của người khác", _clock.Now.AddDays(-1), dueInDays: 13);

        var page = await CreateSut().GetHistoryAsync(ReaderId, 1, 10);

        Assert.Equal(new[] { 2, 1 }, page.Items.Select(l => l.Id));
        Assert.Equal(LoanStatus.DaTra, page.Items[1].Status);
        Assert.Equal("Sách đang mượn", page.Items[0].BookTitle);
    }

    [Fact]
    public async Task GetHistory_ReaderWithoutLoans_ReturnsEmptyPage()
    {
        var page = await CreateSut().GetHistoryAsync(ReaderId, 1, 10);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }
}
