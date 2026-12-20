using ClosedXML.Excel;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Infrastructure.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

public class ReportServiceTests
{
    private readonly FakeLoanRepository _loans = new();
    private readonly FakeFineRepository _fines = new();
    private readonly FakePolicyRepository _policies = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 21, 9, 0, 0));
    private int _nextId = 1;

    public ReportServiceTests() =>
        _policies.Items.Add(new PolicyConfiguration { MaxLoanDays = 14, MaxBooksPerReader = 5, FinePerDay = 5000 });

    private ReportService CreateSut() => new(_loans, _fines, _policies, new ReportExcelExporter(), _clock);

    private static readonly Dictionary<int, BookTitle> Books = new();

    private BookTitle Book(int id) =>
        Books.TryGetValue(id, out var b) && b.Id == id ? b : Books[id] = new BookTitle { Id = id, Title = $"Sách {id}", Author = $"Tác giả {id}" };

    private Loan AddLoan(int bookId, int readerId, DateTime borrowedAt, int dueInDays, DateOnly? returned = null)
    {
        var id = _nextId++;
        var loan = new Loan
        {
            Id = id,
            CopyId = $"C{id}",
            Copy = new Copy { Id = $"C{id}", BookTitle = Book(bookId), BookTitleId = bookId },
            ReaderId = readerId,
            Reader = new Account { Id = readerId, Code = $"R{readerId}", FullName = $"Độc giả {readerId}" },
            BorrowedAt = borrowedAt,
            DueDate = _clock.Today.AddDays(dueInDays),
            ReturnedDate = returned,
            Status = returned is null ? LoanStatus.DangMuon : LoanStatus.DaTra
        };
        _loans.Items.Add(loan);
        return loan;
    }

    private void AddFine(decimal amount, DateTime handledAt, bool paid)
    {
        _fines.Items.Add(new Fine
        {
            Id = _fines.Items.Count + 1, Amount = amount, HandledAt = handledAt,
            PaymentStatus = paid ? PaymentStatus.DaThanhToan : PaymentStatus.ChuaThanhToan,
            PaidAt = paid ? handledAt : null
        });
    }

    [Fact]
    public async Task GetAsync_DefaultsToLast30Days()
    {
        var report = await CreateSut().GetAsync(null, null);

        Assert.Equal(_clock.Today, report.To);
        Assert.Equal(_clock.Today.AddDays(-29), report.From);
    }

    [Fact]
    public async Task GetAsync_CountsOnlyActivityInsideRange()
    {
        var inside = _clock.Now.AddDays(-5);
        AddLoan(1, 10, inside, dueInDays: 5, returned: DateOnly.FromDateTime(inside.AddDays(2)));
        AddLoan(1, 11, inside, dueInDays: 5);
        AddLoan(2, 12, _clock.Now.AddDays(-60), dueInDays: -40, returned: _clock.Today.AddDays(-50));
        AddFine(20_000, inside, paid: true);
        AddFine(30_000, inside, paid: false);
        AddFine(99_000, _clock.Now.AddDays(-90), paid: true);

        var s = (await CreateSut().GetAsync(null, null)).Summary;

        Assert.Equal(2, s.Borrowed);
        Assert.Equal(1, s.Returned);
        Assert.Equal(50_000m, s.FinesIssued);
        Assert.Equal(20_000m, s.FinesCollected);
    }

    [Fact]
    public async Task GetAsync_TopBooksOrderedByBorrowCount()
    {
        var when = _clock.Now.AddDays(-3);
        AddLoan(1, 10, when, 5);
        AddLoan(2, 11, when, 5);
        AddLoan(2, 12, when, 5);
        AddLoan(2, 13, when, 5);

        var top = (await CreateSut().GetAsync(null, null)).TopBooks;

        Assert.Equal(new[] { 2, 1 }, top.Select(t => t.BookTitleId));
        Assert.Equal(3, top[0].Count);
    }

    [Fact]
    public async Task GetAsync_OverdueReadersAggregatedWithAccruedFine()
    {
        var when = _clock.Now.AddDays(-30);
        AddLoan(1, 10, when, dueInDays: -3);          // 3 ngày
        AddLoan(2, 10, when, dueInDays: -1);          // 1 ngày
        AddLoan(3, 11, when, dueInDays: -10);         // 10 ngày
        AddLoan(4, 12, when, dueInDays: 2);           // chưa quá hạn

        var report = await CreateSut().GetAsync(null, null);

        Assert.Equal(3, report.Summary.OverdueNow);
        Assert.Equal(new[] { "R11", "R10" }, report.OverdueReaders.Select(o => o.ReaderCode));
        var r10 = report.OverdueReaders.Single(o => o.ReaderCode == "R10");
        Assert.Equal(2, r10.OverdueLoans);
        Assert.Equal(3, r10.MaxOverdueDays);
        Assert.Equal(20_000m, r10.AccruedFine); // (3 + 1) ngày × 5.000đ
    }

    [Fact]
    public async Task GetAsync_MonthsCoverRangeAndFillEmptyMonths()
    {
        AddLoan(1, 10, new DateTime(2026, 10, 15, 9, 0, 0), 5);
        AddFine(40_000, new DateTime(2026, 12, 2, 9, 0, 0), paid: true);

        var months = (await CreateSut().GetAsync(new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 21))).Months;

        Assert.Equal(new[] { 10, 11, 12 }, months.Select(m => m.Month));
        Assert.Equal(1, months[0].Borrowed);
        Assert.Equal(0, months[1].Borrowed);
        Assert.Equal(40_000m, months[2].FinesCollected);
    }

    [Fact]
    public async Task GetAsync_InvalidRange_Throws()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<DomainException>(() => sut.GetAsync(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 1)));
        await Assert.ThrowsAsync<DomainException>(() => sut.GetAsync(new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public async Task ExportAsync_ProducesWorkbookWithAllSheetsAndNeutralizedText()
    {
        AddLoan(1, 10, _clock.Now.AddDays(-3), dueInDays: -2);
        Book(1).Title = "=HYPERLINK(\"http://x\")";

        var file = await CreateSut().ExportAsync(null, null);

        Assert.EndsWith(".xlsx", file.FileName);
        using var wb = new XLWorkbook(new MemoryStream(file.Content));
        Assert.Equal(
            new[] { "Tổng quan", "Sách mượn nhiều", "Độc giả quá hạn", "Theo tháng" },
            wb.Worksheets.Select(w => w.Name));
        var titleCell = wb.Worksheet("Sách mượn nhiều").Cell(2, 3);
        Assert.False(titleCell.HasFormula);
        Assert.True(titleCell.Style.IncludeQuotePrefix);
        Assert.Equal("=HYPERLINK(\"http://x\")", titleCell.GetString());
        Assert.Equal("R10", wb.Worksheet("Độc giả quá hạn").Cell(2, 1).GetString());
        Books.Clear();
    }
}
