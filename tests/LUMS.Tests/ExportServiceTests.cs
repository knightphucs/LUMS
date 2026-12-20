using System.Text;
using ClosedXML.Excel;
using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Services;
using LUMS.Infrastructure.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>Xuất lịch hạn trả (.ics), lịch sử mượn, khoản quá hạn và nhật ký hệ thống.</summary>
public class ExportServiceTests
{
    private const int ReaderId = 10;

    private readonly FakeLoanRepository _loans = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 21, 9, 0, 0));

    private ExportService CreateSut()
    {
        var loanService = new LoanService(
            _loans, new FakeReservationRepository(), new FakePolicyRepository(), new FakeSystemLogRepository(),
            new FakeUnitOfWork(), _clock, new FakeAccountRepository(), new FakeBookRepository(), new FakeFineRepository(),
            new FakeNotificationRepository());
        var logService = new SystemLogService(_logs);
        return new ExportService(loanService, logService, new ListExcelExporter(), _clock);
    }

    private Loan AddLoan(int id, string title, int dueInDays, int readerId = ReaderId, bool returned = false)
    {
        var loan = new Loan
        {
            Id = id, CopyId = $"C{id}", ReaderId = readerId,
            Reader = new Account { Id = readerId, Code = $"R{readerId}", FullName = $"Độc giả {readerId}" },
            BorrowedAt = _clock.Now.AddDays(-10), DueDate = _clock.Today.AddDays(dueInDays),
            ReturnedDate = returned ? _clock.Today : null,
            Status = returned ? LoanStatus.DaTra : dueInDays < 0 ? LoanStatus.QuaHan : LoanStatus.DangMuon,
            Copy = new Copy { Id = $"C{id}", BookTitleId = id, BookTitle = new BookTitle { Id = id, Title = title } }
        };
        _loans.Items.Add(loan);
        return loan;
    }

    private static IXLWorksheet Open(ExportFile f) => new XLWorkbook(new MemoryStream(f.Content)).Worksheet(1);

    // ---------- Lịch .ics ----------

    [Fact]
    public async Task ExportDueCalendarAsync_AllLoans_OneEventEachWithReminder()
    {
        AddLoan(1, "Giải tích", 3);
        AddLoan(2, "Đại số", 5);
        AddLoan(3, "Của người khác", 1, readerId: 99);

        var file = await CreateSut().ExportDueCalendarAsync(ReaderId, null);

        var text = Encoding.UTF8.GetString(file.Content);
        Assert.Equal("text/calendar", file.ContentType);
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", text);
        Assert.Equal(2, text.Split("BEGIN:VEVENT").Length - 1);
        Assert.Contains("DTSTART;VALUE=DATE:20261224", text);
        Assert.Contains("SUMMARY:Trả sách: Giải tích", text);
        Assert.Contains("TRIGGER:-P1D", text);
        Assert.DoesNotContain("Của người khác", text);
    }

    [Fact]
    public async Task ExportDueCalendarAsync_SingleLoan_FileNamedByDueDate()
    {
        AddLoan(1, "Giải tích", 3);
        AddLoan(2, "Đại số", 5);

        var file = await CreateSut().ExportDueCalendarAsync(ReaderId, 2);

        Assert.Equal("HanTra_2026-12-26.ics", file.FileName);
        var text = Encoding.UTF8.GetString(file.Content);
        Assert.Contains("Đại số", text);
        Assert.DoesNotContain("Giải tích", text);
    }

    [Fact]
    public async Task ExportDueCalendarAsync_LoanOfAnotherReader_IsNotFound()
    {
        AddLoan(1, "Sách người khác", 3, readerId: 99);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().ExportDueCalendarAsync(ReaderId, 1));
    }

    [Fact]
    public async Task ExportDueCalendarAsync_NoLoans_Throws()
    {
        await Assert.ThrowsAsync<DomainException>(() => CreateSut().ExportDueCalendarAsync(ReaderId, null));
    }

    [Fact]
    public void DueCalendar_EscapesSpecialCharactersAndStripsLineBreaks()
    {
        var loan = new LoanDto(1, "C1", "A, B; C\r\nEND:VEVENT", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 20), 0, false, 0m, null);

        var text = Encoding.UTF8.GetString(DueCalendar.Build(new[] { loan }, _clock.Now).Content);

        Assert.Contains("SUMMARY:Trả sách: A\\, B\\; C\\nEND:VEVENT", text.Replace("\\n", "\\n"));
        Assert.Equal(1, text.Split("\r\nEND:VEVENT\r\n").Length - 1);
    }

    // ---------- Excel ----------

    [Fact]
    public async Task ExportLoanHistoryAsync_ContainsOnlyThisReadersLoansIncludingReturned()
    {
        AddLoan(1, "Giải tích", 3);
        AddLoan(2, "Đại số", -2, returned: true);
        AddLoan(3, "Sách người khác", 3, readerId: 99);

        var sheet = Open(await CreateSut().ExportLoanHistoryAsync(ReaderId));

        Assert.Equal(3, sheet.RowsUsed().Count()); // tiêu đề + 2 dòng
        var titles = new[] { sheet.Cell(2, 2).GetString(), sheet.Cell(3, 2).GetString() };
        Assert.Contains("Giải tích", titles);
        Assert.Contains("Đại số", titles);
        Assert.DoesNotContain("Sách người khác", titles);
    }

    [Fact]
    public async Task ExportOverdueLoansAsync_ListsOnlyOverdueOpenLoans()
    {
        AddLoan(1, "Quá hạn", -4);
        AddLoan(2, "Còn hạn", 4);
        AddLoan(3, "Đã trả", -9, returned: true);

        var file = await CreateSut().ExportOverdueLoansAsync();

        var sheet = Open(file);
        Assert.Equal("QuaHan_2026-12-21.xlsx", file.FileName);
        Assert.Equal(2, sheet.RowsUsed().Count());
        Assert.Equal("Quá hạn", sheet.Cell(2, 4).GetString());
        Assert.Equal(4, sheet.Cell(2, 7).GetValue<int>());
    }

    [Fact]
    public async Task ExportOverdueLoansAsync_MoreThanOnePage_ExportsEveryRow()
    {
        for (var i = 1; i <= 120; i++) AddLoan(i, $"Sách {i}", -1, readerId: i);

        var sheet = Open(await CreateSut().ExportOverdueLoansAsync());

        Assert.Equal(121, sheet.RowsUsed().Count());
    }

    [Fact]
    public async Task ExportSystemLogAsync_RespectsFilterAndNeutralizesFormulas()
    {
        var admin = new Account { Id = 1, FullName = "=HYPERLINK(\"http://x\")", Role = Role.Admin };
        _logs.Items.Add(new SystemLog { Id = 1, Account = admin, AccountId = 1, Timestamp = _clock.Now, Action = "Khóa tài khoản #5" });
        _logs.Items.Add(new SystemLog { Id = 2, Account = admin, AccountId = 1, Timestamp = _clock.Now, Action = "Duyệt tài khoản #6" });

        var sheet = Open(await CreateSut().ExportSystemLogAsync(new SystemLogCriteria { Keyword = "Khóa" }));

        Assert.Equal(2, sheet.RowsUsed().Count());
        Assert.Equal("Khóa tài khoản #5", sheet.Cell(2, 4).GetString());
        var name = sheet.Cell(2, 2);
        Assert.False(name.HasFormula);
        Assert.True(name.Style.IncludeQuotePrefix);
    }

    [Fact]
    public async Task ExportSystemLogAsync_InvalidRange_Throws()
    {
        var criteria = new SystemLogCriteria { From = new DateOnly(2026, 12, 20), To = new DateOnly(2026, 12, 1) };

        await Assert.ThrowsAsync<DomainException>(() => CreateSut().ExportSystemLogAsync(criteria));
    }
}
