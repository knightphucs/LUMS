using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>FR-02-04 / UC-02-04: ghi nhận sách Hỏng/Mất và thu phạt.</summary>
public class FineServiceTests
{
    private const int LibrarianId = 2;
    private const int ReaderId = 10;
    private const string CopyCode = "LUMS-CS101-001";

    private readonly FakeFineRepository _fines = new();
    private readonly FakeLoanRepository _loans = new();
    private readonly FakeBookRepository _books = new();
    private readonly FakePolicyRepository _policies = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 15, 9, 0, 0));
    private readonly Account _reader = new() { Id = ReaderId, Code = "22300123", FullName = "Nguyễn Văn A", Email = "a@sv.edu.vn" };

    private FineService CreateSut() => new(_fines, _loans, _books, _policies, _logs, _uow, _clock, _notifications, _accounts);

    private void UsePolicy(decimal damage = 60_000m, decimal loss = 250_000m, decimal perDay = 5_000m) =>
        _policies.Items.Add(new PolicyConfiguration
        {
            MaxLoanDays = 14, MaxBooksPerReader = 5, MaxReservations = 3,
            FinePerDay = perDay, DamageFee = damage, LossFee = loss
        });

    private Copy AddCopy(CopyStatus status = CopyStatus.SanSang)
    {
        var book = new BookTitle { Id = 1, Title = "Lập trình C# Cơ bản" };
        var copy = new Copy { Id = CopyCode, BookTitleId = 1, BookTitle = book, Status = status };
        book.Copies.Add(copy);
        _books.Items.Add(book);
        return copy;
    }

    private Loan AddOpenLoan(int dueInDays)
    {
        var copy = AddCopy(CopyStatus.DangDuocMuon);
        var loan = new Loan
        {
            Id = 7, CopyId = copy.Id, Copy = copy, ReaderId = ReaderId, Reader = _reader,
            BorrowedAt = _clock.Now.AddDays(dueInDays - 14), DueDate = _clock.Today.AddDays(dueInDays),
            Status = dueInDays < 0 ? LoanStatus.QuaHan : LoanStatus.DangMuon
        };
        _loans.Items.Add(loan);
        return loan;
    }

    private static RecordIncidentRequest Request(FineType type, decimal amount, string? note = null) =>
        new() { CopyId = CopyCode, Type = type, Amount = amount, Note = note };

    private async Task AssertNothingSavedAsync<TException>(Func<Task> act) where TException : Exception
    {
        await Assert.ThrowsAsync<TException>(act);
        Assert.Empty(_fines.Items);
        Assert.Empty(_logs.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    // ===================== GetIncidentPreviewAsync =====================

    [Fact]
    public async Task GetIncidentPreviewAsync_ReturnsBorrowerAndPolicyFees()
    {
        UsePolicy();
        AddOpenLoan(dueInDays: -3);

        var p = await CreateSut().GetIncidentPreviewAsync($"  {CopyCode} ");

        Assert.Equal(CopyCode, p.CopyId);
        Assert.Equal("22300123", p.ReaderCode);
        Assert.Equal(3, p.OverdueDays);
        Assert.Equal(15_000m, p.OverdueFine);
        Assert.Equal(60_000m, p.DefaultFee(FineType.Hong));
        Assert.Equal(250_000m, p.DefaultFee(FineType.Mat));
    }

    [Fact]
    public async Task GetIncidentPreviewAsync_NoPolicy_UsesDefaultFees()
    {
        AddOpenLoan(dueInDays: 2);

        var p = await CreateSut().GetIncidentPreviewAsync(CopyCode);

        Assert.Equal(PolicyConfiguration.DefaultDamageFee, p.DamageFee);
        Assert.Equal(PolicyConfiguration.DefaultLossFee, p.LossFee);
    }

    [Fact]
    public async Task GetIncidentPreviewAsync_CopyNotOnLoan_ThrowsDomain()
    {
        AddCopy(CopyStatus.SanSang);

        var ex = await Assert.ThrowsAsync<DomainException>(() => CreateSut().GetIncidentPreviewAsync(CopyCode));

        Assert.Contains("không có ai đang mượn", ex.Message);
    }

    [Fact]
    public async Task GetIncidentPreviewAsync_UnknownCopy_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().GetIncidentPreviewAsync("KHONG-CO"));
    }

    // ===================== RecordIncidentAsync =====================

    [Theory]
    [InlineData(FineType.Hong, CopyStatus.Hong)]
    [InlineData(FineType.Mat, CopyStatus.Mat)]
    public async Task RecordIncidentAsync_CreatesUnpaidFine_UpdatesCopy_ClosesLoan_LogsAndSavesOnce(
        FineType type, CopyStatus expectedCopy)
    {
        UsePolicy();
        var loan = AddOpenLoan(dueInDays: 5);

        var result = await CreateSut().RecordIncidentAsync(Request(type, 80_000m, "  Rách bìa  "), LibrarianId);

        var fine = Assert.Single(_fines.Items);
        Assert.Equal(type, fine.Type);
        Assert.Equal(80_000m, fine.Amount);
        Assert.Equal("Rách bìa", fine.Note);
        Assert.Equal(ReaderId, fine.ReaderId);
        Assert.Equal(LibrarianId, fine.LibrarianId);
        Assert.Equal(loan.Id, fine.LoanId);
        Assert.Equal(CopyCode, fine.CopyId);
        Assert.Equal(PaymentStatus.ChuaThanhToan, fine.PaymentStatus);
        Assert.Equal(_clock.Now, fine.HandledAt);

        Assert.Equal(expectedCopy, loan.Copy.Status);
        Assert.Equal(LoanStatus.DaTra, loan.Status);
        Assert.Equal(_clock.Today, loan.ReturnedDate);

        Assert.Equal(fine.Id, result.FineId);
        Assert.Equal(expectedCopy, result.NewCopyStatus);
        Assert.Equal(0m, result.OverdueFine);

        var log = Assert.Single(_logs.Items);
        Assert.Equal(LibrarianId, log.AccountId);
        Assert.Equal($"Copy:{CopyCode}", log.RelatedObject);
        Assert.Contains("phí mặc định", log.Action); // 80.000đ khác phí mặc định → ghi lại trong nhật ký
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task RecordIncidentAsync_WhenOverdue_AlsoCreatesLateFine()
    {
        UsePolicy(perDay: 5_000m);
        AddOpenLoan(dueInDays: -4);

        var result = await CreateSut().RecordIncidentAsync(Request(FineType.Mat, 250_000m), LibrarianId);

        Assert.Equal(2, _fines.Items.Count);
        var late = Assert.Single(_fines.Items, f => f.Type == FineType.TreHan);
        Assert.Equal(20_000m, late.Amount);
        Assert.Equal(PaymentStatus.ChuaThanhToan, late.PaymentStatus);
        Assert.Equal(20_000m, result.OverdueFine);
        Assert.Equal(270_000m, result.Total);
        Assert.DoesNotContain("phí mặc định", _logs.Items.Single().Action);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    [InlineData(10_000_001)]
    [InlineData(1500.5)]
    public async Task RecordIncidentAsync_InvalidAmount_ThrowsAndDoesNotSave(double amount)
    {
        var loan = AddOpenLoan(dueInDays: 2);

        await AssertNothingSavedAsync<DomainException>(
            () => CreateSut().RecordIncidentAsync(Request(FineType.Hong, (decimal)amount), LibrarianId));
        Assert.Equal(CopyStatus.DangDuocMuon, loan.Copy.Status);
        Assert.Null(loan.ReturnedDate);
    }

    [Fact]
    public async Task RecordIncidentAsync_LateFeeType_Rejected()
    {
        AddOpenLoan(dueInDays: 2);

        await AssertNothingSavedAsync<DomainException>(
            () => CreateSut().RecordIncidentAsync(Request(FineType.TreHan, 10_000m), LibrarianId));
    }

    [Fact]
    public async Task RecordIncidentAsync_NoteTooLong_Rejected()
    {
        AddOpenLoan(dueInDays: 2);

        await AssertNothingSavedAsync<DomainException>(() => CreateSut().RecordIncidentAsync(
            Request(FineType.Hong, 50_000m, new string('x', RecordIncidentRequest.NoteMaxLength + 1)), LibrarianId));
    }

    [Fact]
    public async Task RecordIncidentAsync_CopyNotOnLoan_Rejected()
    {
        var copy = AddCopy(CopyStatus.SanSang);

        await AssertNothingSavedAsync<DomainException>(
            () => CreateSut().RecordIncidentAsync(Request(FineType.Hong, 50_000m), LibrarianId));
        Assert.Equal(CopyStatus.SanSang, copy.Status);
    }

    // ===================== MarkPaidAsync / GetFinesAsync =====================

    private Fine AddFine(int id, PaymentStatus status, decimal amount = 50_000m, int minutesAgo = 10)
    {
        var fine = new Fine
        {
            Id = id, ReaderId = ReaderId, Reader = _reader, LibrarianId = LibrarianId, Type = FineType.Hong,
            Amount = amount, HandledAt = _clock.Now.AddMinutes(-minutesAgo), PaymentStatus = status
        };
        _fines.Items.Add(fine);
        return fine;
    }

    [Fact]
    public async Task MarkPaidAsync_NotifiesReader()
    {
        AddFine(5, PaymentStatus.ChuaThanhToan, amount: 50_000m);

        await CreateSut().MarkPaidAsync(5, LibrarianId);

        var n = Assert.Single(_notifications.Items);
        Assert.Equal(ReaderId, n.AccountId);
        Assert.Equal(NotificationType.DaThanhToan, n.Type);
        Assert.Contains("50.000đ", n.Message);
    }

    [Fact]
    public async Task RecordIncidentAsync_NotifiesAdminsExceptTheRecordingLibrarian()
    {
        UsePolicy();
        AddOpenLoan(dueInDays: 5);
        _accounts.Items.Add(new Account { Id = 1, Role = Role.Admin, Status = AccountStatus.HoatDong });
        _accounts.Items.Add(new Account { Id = LibrarianId, Role = Role.Admin, Status = AccountStatus.HoatDong });
        _accounts.Items.Add(new Account { Id = 3, Role = Role.ThuThu, Status = AccountStatus.HoatDong });

        await CreateSut().RecordIncidentAsync(Request(FineType.Hong, 80_000m), LibrarianId);

        var n = Assert.Single(_notifications.Items, x => x.Type == NotificationType.SachHongMat);
        Assert.Equal(1, n.AccountId);
        Assert.Contains("80.000đ", n.Message);
    }

    [Fact]
    public async Task RecordIncidentAsync_NotifiesReaderWithTotalFine()
    {
        UsePolicy();
        AddOpenLoan(dueInDays: 5);

        await CreateSut().RecordIncidentAsync(Request(FineType.Hong, 80_000m), LibrarianId);

        var n = Assert.Single(_notifications.Items);
        Assert.Equal(ReaderId, n.AccountId);
        Assert.Equal(NotificationType.PhieuPhat, n.Type);
        Assert.Contains("80.000đ", n.Message);
    }

    [Fact]
    public async Task MarkPaidAsync_SetsPaidStatusAndTime_LogsAndSavesOnce()
    {
        var fine = AddFine(5, PaymentStatus.ChuaThanhToan);

        await CreateSut().MarkPaidAsync(5, LibrarianId);

        Assert.Equal(PaymentStatus.DaThanhToan, fine.PaymentStatus);
        Assert.Equal(_clock.Now, fine.PaidAt);
        var log = Assert.Single(_logs.Items);
        Assert.Equal("Fine:5", log.RelatedObject);
        Assert.Contains("Thu tiền phạt", log.Action);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task MarkPaidAsync_AlreadyPaid_ThrowsAndDoesNotSave()
    {
        AddFine(5, PaymentStatus.DaThanhToan);

        await Assert.ThrowsAsync<DomainException>(() => CreateSut().MarkPaidAsync(5, LibrarianId));
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task MarkPaidAsync_Unknown_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().MarkPaidAsync(99, LibrarianId));
    }

    [Fact]
    public async Task MarkPaidAsync_CountsTowardsCollectedOnPaymentDay()
    {
        var fine = AddFine(5, PaymentStatus.ChuaThanhToan);
        fine.HandledAt = _clock.Now.AddDays(-40); // lập phiếu tháng trước, thu tiền hôm nay

        await CreateSut().MarkPaidAsync(5, LibrarianId);

        var start = _clock.Today.ToDateTime(TimeOnly.MinValue);
        Assert.Equal(50_000m, await _fines.SumCollectedAsync(start, start.AddDays(1)));
    }

    [Fact]
    public async Task GetFinesAsync_FiltersUnpaidAndReader_NewestFirst()
    {
        AddFine(1, PaymentStatus.ChuaThanhToan, minutesAgo: 30);
        AddFine(2, PaymentStatus.DaThanhToan, minutesAgo: 20);
        AddFine(3, PaymentStatus.ChuaThanhToan, minutesAgo: 10);
        var other = new Account { Id = 11, Code = "22300456", FullName = "Lê Văn C" };
        _fines.Items.Add(new Fine { Id = 4, ReaderId = 11, Reader = other, Amount = 1, HandledAt = _clock.Now });

        var unpaid = await CreateSut().GetFinesAsync("22300123", unpaidOnly: true);
        var all = await CreateSut().GetFinesAsync(null, unpaidOnly: false);

        Assert.Equal(new[] { 3, 1 }, unpaid.Select(f => f.Id));
        Assert.Equal(4, all.Count);
        Assert.Equal("Nguyễn Văn A", unpaid[0].ReaderName);
    }

    [Fact]
    public async Task GetPaidFineAsync_OnlyReturnsReceiptAfterPayment()
    {
        var fine = AddFine(5, PaymentStatus.ChuaThanhToan);
        fine.Copy = AddCopy();
        fine.CopyId = fine.Copy.Id;
        var service = CreateSut();

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetPaidFineAsync(99));
        await Assert.ThrowsAsync<DomainException>(() => service.GetPaidFineAsync(fine.Id));

        await service.MarkPaidAsync(fine.Id, LibrarianId);
        var receipt = await service.GetPaidFineAsync(fine.Id);

        Assert.Equal(fine.Id, receipt.Id);
        Assert.Equal(_reader.FullName, receipt.ReaderName);
        Assert.Equal(fine.Copy.BookTitle.Title, receipt.BookTitle);
        Assert.Equal(fine.Amount, receipt.Amount);
        Assert.Equal(_clock.Now, receipt.PaidAt);
        Assert.Equal(1, _uow.SaveCount);
    }
}
