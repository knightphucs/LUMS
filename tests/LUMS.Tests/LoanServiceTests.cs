using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;
using LUMS.Core.Dtos;

namespace LUMS.Tests;

public class LoanServiceTests
{
    private const int ReaderId = 10;
    private const int BookId = 1;

    private readonly FakeLoanRepository _loans = new();
    private readonly FakeReservationRepository _reservations = new();
    private readonly FakePolicyRepository _policies = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 12, 9, 0, 0));
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakeBookRepository _books = new();
    private readonly FakeFineRepository _fines = new();

    private LoanService CreateSut() =>
        new(_loans, _reservations, _policies, _logs, _uow, _clock, _accounts, _books, _fines, _notifications);

    private Loan AddLoan(int id, int dueInDays, int readerId = ReaderId)
    {
        var loan = new Loan
        {
            Id = id,
            CopyId = $"LUMS-CS101-00{id}",
            ReaderId = readerId,
            BorrowedAt = _clock.Now.AddDays(dueInDays - 14),
            DueDate = _clock.Today.AddDays(dueInDays),
            Status = dueInDays < 0 ? LoanStatus.QuaHan : LoanStatus.DangMuon,
            Copy = new Copy
            {
                Id = $"LUMS-CS101-00{id}",
                BookTitleId = BookId,
                BookTitle = new BookTitle { Id = BookId, Title = "Lập trình C# Cơ bản" }
            }
        };
        _loans.Items.Add(loan);
        return loan;
    }

    [Fact]
    public async Task GetBorrowersByBook_ReturnsOnlyOpenLoansOfThatBook_WithOverdueFlag()
    {
        var onTime = AddLoan(1, dueInDays: 3);
        var overdue = AddLoan(2, dueInDays: -2);
        var returned = AddLoan(3, dueInDays: 3);
        returned.ReturnedDate = _clock.Today;
        var other = AddLoan(4, dueInDays: 3);
        other.Copy.BookTitleId = BookId + 1;
        foreach (var l in new[] { onTime, overdue, returned, other })
        {
            l.Reader = new Account { Id = l.ReaderId, FullName = "SV " + l.Id, Code = "2230" + l.Id };
        }

        var result = await CreateSut().GetBorrowersByBookAsync(BookId);

        Assert.Equal(new[] { onTime.CopyId, overdue.CopyId }, result.Select(b => b.CopyId));
        Assert.False(result[0].IsOverdue);
        Assert.True(result[1].IsOverdue);
        Assert.Equal("SV 1", result[0].ReaderName);
    }

    [Fact]
    public async Task RenewAsync_Success_UsesPolicyDays_WritesLogAndSavesOnce()
    {
        _policies.Items.Add(new PolicyConfiguration { MaxLoanDays = 7, MaxBooksPerReader = 5, FinePerDay = 5000 });
        var loan = AddLoan(id: 1, dueInDays: 3);

        var result = await CreateSut().RenewAsync(1, ReaderId);

        Assert.Equal(_clock.Today.AddDays(3 + 7), result.NewDueDate);
        Assert.Equal(1, result.RenewalCount);
        Assert.Equal(result.NewDueDate, loan.DueDate);
        Assert.Single(_logs.Items);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task RenewAsync_WhenNoPolicyConfigured_FallsBackToDefault14Days()
    {
        AddLoan(id: 1, dueInDays: 0);

        var result = await CreateSut().RenewAsync(1, ReaderId);

        Assert.Equal(_clock.Today.AddDays(14), result.NewDueDate);
    }

    [Fact]
    public async Task RenewAsync_WhenAnotherReaderReserved_ThrowsAndDoesNotSave()
    {
        AddLoan(id: 1, dueInDays: 3);
        _reservations.Pending.Add((BookId, ReaderId: 99));

        await Assert.ThrowsAsync<DomainException>(() => CreateSut().RenewAsync(1, ReaderId));

        Assert.Equal(0, _uow.SaveCount);
        Assert.Empty(_logs.Items);
    }

    [Fact]
    public async Task RenewAsync_WhenOwnReservation_DoesNotBlock()
    {
        AddLoan(id: 1, dueInDays: 3);
        _reservations.Pending.Add((BookId, ReaderId: ReaderId));

        var result = await CreateSut().RenewAsync(1, ReaderId);

        Assert.Equal(1, result.RenewalCount);
    }

    [Fact]
    public async Task RenewAsync_WhenOverdue_Throws()
    {
        AddLoan(id: 1, dueInDays: -2);

        await Assert.ThrowsAsync<DomainException>(() => CreateSut().RenewAsync(1, ReaderId));
    }

    [Fact]
    public async Task RenewAsync_WhenLoanBelongsToSomeoneElse_ThrowsForbidden()
    {
        AddLoan(id: 1, dueInDays: 3, readerId: 77);

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateSut().RenewAsync(1, ReaderId));
    }

    [Fact]
    public async Task RenewAsync_WhenLoanMissing_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().RenewAsync(404, ReaderId));
    }

    [Fact]
    public async Task GetActiveLoansAsync_MarksRenewableBlockedAndOverdueRows()
    {
        _policies.Items.Add(new PolicyConfiguration { MaxLoanDays = 14, MaxBooksPerReader = 5, FinePerDay = 5000 });
        AddLoan(id: 1, dueInDays: 3);
        AddLoan(id: 2, dueInDays: -3);

        var rows = await CreateSut().GetActiveLoansAsync(ReaderId);

        var ok = rows.Single(r => r.Id == 1);
        var overdue = rows.Single(r => r.Id == 2);
        Assert.True(ok.CanRenew);
        Assert.False(overdue.CanRenew);
        Assert.True(overdue.IsOverdue);
        Assert.Equal(15000m, overdue.OverdueFine);
    }


    [Fact]
    public async Task RenewAsync_UsesUpdatedPolicyImmediately()
    {
        // Arrange: chính sách ban đầu là 7 ngày
        _policies.Items.Add(new PolicyConfiguration
        {
            MaxLoanDays = 7,
            MaxBooksPerReader = 5,
            MaxReservations = 3,
            FinePerDay = 5000m
        });

        // Admin cập nhật chính sách lên 12 ngày
        var policyService = new PolicyService(
            _policies, _logs, _uow, _clock);

        await policyService.UpdateAsync(
            new UpdatePolicyRequest(
                MaxLoanDays: 12,
                MaxBooksPerReader: 5,
                MaxReservations: 3,
                FinePerDay: 5000m),
            adminId: 99);

        // Tạo khoản mượn còn hạn 3 ngày
        AddLoan(id: 10, dueInDays: 3);

        // Act: gia hạn ngay sau khi cập nhật chính sách
        var result = await CreateSut().RenewAsync(10, ReaderId);

        // Assert: sử dụng 12 ngày mới, không phải 7 ngày cũ
        Assert.Equal(_clock.Today.AddDays(3 + 12), result.NewDueDate);
    }

    [Fact]
    public async Task GetActiveLoansAsync_UsesUpdatedFinePolicyImmediately()
    {
        // Arrange: mức phạt ban đầu là 5.000 đồng/ngày
        _policies.Items.Add(new PolicyConfiguration
        {
            MaxLoanDays = 14,
            MaxBooksPerReader = 5,
            MaxReservations = 3,
            FinePerDay = 5000m
        });

        // Admin cập nhật mức phạt lên 8.000 đồng/ngày
        var policyService = new PolicyService(
            _policies, _logs, _uow, _clock);

        await policyService.UpdateAsync(
            new UpdatePolicyRequest(
                MaxLoanDays: 14,
                MaxBooksPerReader: 5,
                MaxReservations: 3,
                FinePerDay: 8000m),
            adminId: 99);

        // Khoản mượn quá hạn 3 ngày
        AddLoan(id: 11, dueInDays: -3);

        // Act
        var rows = await CreateSut().GetActiveLoansAsync(ReaderId);

        // Assert: 3 ngày x 8.000 đồng = 24.000 đồng
        var overdue = Assert.Single(rows);
        Assert.True(overdue.IsOverdue);
        Assert.Equal(24000m, overdue.OverdueFine);
    }

    // ===== FR-02-01 · CheckOutAsync =====

    private const int LibrarianId = 2;
    private const string ReaderCode = "22300123";
    private const string CopyCode = "LUMS-9786040123-001";

    private Account AddReader(
        int id = ReaderId, string code = ReaderCode, AccountStatus status = AccountStatus.HoatDong, Role role = Role.DocGia)
    {
        var account = new Account
        {
            Id = id,
            Code = code,
            FullName = "Nguyễn Văn An",
            Email = $"{code}@student.edu.vn",
            Role = role,
            ReaderType = role == Role.DocGia ? ReaderType.SinhVien : null,
            Status = status
        };
        _accounts.Items.Add(account);
        return account;
    }

    private Copy AddCopy(string copyId = CopyCode, CopyStatus status = CopyStatus.SanSang, int bookId = 5)
    {
        var book = _books.Items.FirstOrDefault(b => b.Id == bookId);
        if (book is null)
        {
            book = new BookTitle { Id = bookId, Title = "Cấu trúc dữ liệu và giải thuật" };
            _books.Items.Add(book);
        }

        var copy = new Copy { Id = copyId, BookTitleId = bookId, BookTitle = book, Status = status, Shelf = "A1" };
        book.Copies.Add(copy);
        return copy;
    }

    private void UsePolicy(int maxLoanDays = 14, int maxBooks = 5) =>
        _policies.Items.Add(new PolicyConfiguration
        {
            MaxLoanDays = maxLoanDays,
            MaxBooksPerReader = maxBooks,
            MaxReservations = 3,
            FinePerDay = 5000m
        });

    private async Task AssertNothingSavedAsync(Func<Task> act, Type expected)
    {
        var loansBefore = _loans.Items.Count;
        var ex = await Assert.ThrowsAnyAsync<Exception>(act);
        Assert.IsType(expected, ex);
        Assert.Equal(loansBefore, _loans.Items.Count);
        Assert.Equal(0, _uow.SaveCount);
        Assert.Empty(_logs.Items);
    }

    [Fact]
    public async Task CheckOutAsync_Valid_CreatesLoanUpdatesCopyWritesLogAndSavesOnce()
    {
        UsePolicy(maxLoanDays: 10);
        AddReader();
        var copy = AddCopy();
        AddLoan(id: 1, dueInDays: 5); // đang mượn sẵn 1 cuốn

        var result = await CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId);

        var loan = _loans.Items.Single(l => l.CopyId == CopyCode);
        Assert.Equal(ReaderId, loan.ReaderId);
        Assert.Equal(LibrarianId, loan.LibrarianId);
        Assert.Equal(LoanStatus.DangMuon, loan.Status);
        Assert.Equal(_clock.Now, loan.BorrowedAt);
        Assert.Equal(_clock.Today.AddDays(10), loan.DueDate);
        Assert.Equal(CopyStatus.DangDuocMuon, copy.Status);

        Assert.Equal(loan.Id, result.LoanId);
        Assert.Equal(loan.DueDate, result.DueDate);
        Assert.Equal("Cấu trúc dữ liệu và giải thuật", result.BookTitle);
        Assert.Equal(2, result.Reader.ActiveLoanCount);

        var log = Assert.Single(_logs.Items);
        Assert.Equal(LibrarianId, log.AccountId);
        Assert.Contains(CopyCode, log.Action);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task CheckOutAsync_WhenNoPolicyConfigured_DueDateIsDefault14Days()
    {
        AddReader();
        AddCopy();

        var result = await CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId);

        Assert.Equal(_clock.Today.AddDays(14), result.DueDate);
    }

    [Fact]
    public async Task CheckOutAsync_TrimsScannedCodes()
    {
        AddReader();
        AddCopy();

        var result = await CreateSut().CheckOutAsync($"  {ReaderCode} ", $" {CopyCode}\t", LibrarianId);

        Assert.Equal(CopyCode, result.CopyId);
    }

    [Fact]
    public async Task CheckOutAsync_WhenReaderReachedMaxBooks_ThrowsAndDoesNotSave()
    {
        UsePolicy(maxBooks: 2);
        AddReader();
        var copy = AddCopy();
        AddLoan(id: 1, dueInDays: 5);
        AddLoan(id: 2, dueInDays: -1); // quá hạn vẫn tính là đang mượn

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId));

        Assert.Contains("tối đa 2", ex.Message);
        Assert.Equal(CopyStatus.SanSang, copy.Status);
        Assert.Equal(2, _loans.Items.Count);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task CheckOutAsync_WhenReaderHasUnpaidFine_ThrowsAndDoesNotSave()
    {
        AddReader();
        var copy = AddCopy();
        _fines.Items.Add(new Fine { ReaderId = ReaderId, Amount = 15000m, PaymentStatus = PaymentStatus.ChuaThanhToan });

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId));

        Assert.Contains("15.000đ", ex.Message);
        Assert.Equal(CopyStatus.SanSang, copy.Status);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task CheckOutAsync_WhenReaderKeepsOverdueBook_ThrowsWithAccruingFineAndDoesNotSave()
    {
        // Bug Hảo báo: Độc giả giữ sách quá hạn (phạt tạm tính, chưa có phiếu phạt) vẫn mượn thêm được.
        UsePolicy();
        AddReader();
        var copy = AddCopy();
        AddLoan(id: 1, dueInDays: -3); // trễ 3 ngày × 5.000đ
        AddLoan(id: 2, dueInDays: 4);  // còn hạn, không phạt

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId));

        Assert.Contains("phạt chưa thanh toán: 15.000đ", ex.Message);
        Assert.Equal(CopyStatus.SanSang, copy.Status);
        Assert.Equal(2, _loans.Items.Count);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task CirculationReader_UnpaidFines_IncludesIssuedAndAccruingFines()
    {
        UsePolicy();
        AddReader();
        AddLoan(id: 1, dueInDays: -2); // 10.000đ tạm tính
        _fines.Items.Add(new Fine { ReaderId = ReaderId, Amount = 7000m, PaymentStatus = PaymentStatus.ChuaThanhToan });

        var reader = await CreateSut().GetCirculationReaderAsync(ReaderCode);

        Assert.Equal(17000m, reader.UnpaidFines);
        Assert.False(reader.CanBorrow);
        Assert.Contains("17.000đ", reader.BlockedReason);
    }

    [Fact]
    public async Task CheckOutAsync_WhenOtherLoansAreNotOverdue_DoesNotBlock()
    {
        UsePolicy();
        AddReader();
        AddCopy();
        AddLoan(id: 1, dueInDays: 0); // đến hạn hôm nay, chưa trễ

        var result = await CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId);

        Assert.Equal(2, result.Reader.ActiveLoanCount);
        Assert.Equal(0m, result.Reader.UnpaidFines);
    }

    [Fact]
    public async Task CheckOutAsync_PaidFinesAndOtherReadersFines_DoNotBlock()
    {
        AddReader();
        AddCopy();
        _fines.Items.Add(new Fine { ReaderId = ReaderId, Amount = 20000m, PaymentStatus = PaymentStatus.DaThanhToan });
        _fines.Items.Add(new Fine { ReaderId = 99, Amount = 20000m, PaymentStatus = PaymentStatus.ChuaThanhToan });

        var result = await CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId);

        Assert.Equal(1, result.Reader.ActiveLoanCount);
    }

    [Theory]
    [InlineData(CopyStatus.DangDuocMuon, "đang được mượn")]
    [InlineData(CopyStatus.Hong, "hỏng")]
    [InlineData(CopyStatus.Mat, "mất")]
    public async Task CheckOutAsync_WhenCopyNotAvailable_ThrowsWithReason(CopyStatus status, string reason)
    {
        AddReader();
        var copy = AddCopy(status: status);

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId));

        Assert.Contains(reason, ex.Message);
        Assert.Equal(status, copy.Status);
        Assert.Equal(0, _uow.SaveCount);
        Assert.Empty(_logs.Items);
    }

    [Fact]
    public async Task CheckOutAsync_WhenCopyHeldForThisReader_SucceedsAndCompletesReservation()
    {
        AddReader();
        var copy = AddCopy(status: CopyStatus.DangGiuCho);
        var reservation = new Reservation
        {
            Id = 1, ReaderId = ReaderId, BookTitleId = copy.BookTitleId, Status = ReservationStatus.SanSangNhanSach
        };
        _reservations.Items.Add(reservation);

        await CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId);

        Assert.Equal(CopyStatus.DangDuocMuon, copy.Status);
        Assert.Equal(ReservationStatus.DaHoanTat, reservation.Status);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task CheckOutAsync_WhenCopyHeldForAnotherReader_Throws()
    {
        AddReader();
        var copy = AddCopy(status: CopyStatus.DangGiuCho);
        _reservations.Items.Add(new Reservation
        {
            Id = 1, ReaderId = 99, BookTitleId = copy.BookTitleId, Status = ReservationStatus.SanSangNhanSach
        });

        await AssertNothingSavedAsync(
            () => CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId), typeof(DomainException));
        Assert.Equal(CopyStatus.DangGiuCho, copy.Status);
    }

    [Theory]
    [InlineData(AccountStatus.Khoa, "bị khóa")]
    [InlineData(AccountStatus.ChoXacNhan, "chưa được xác nhận")]
    public async Task CheckOutAsync_WhenReaderNotActive_Throws(AccountStatus status, string reason)
    {
        AddReader(status: status);
        AddCopy();

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId));

        Assert.Contains(reason, ex.Message);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task CheckOutAsync_WhenCopyMissing_ThrowsNotFound()
    {
        AddReader();

        await AssertNothingSavedAsync(
            () => CreateSut().CheckOutAsync(ReaderCode, "LUMS-KHONG-CO", LibrarianId), typeof(NotFoundException));
    }

    [Fact]
    public async Task CheckOutAsync_WhenReaderMissing_ThrowsNotFound()
    {
        AddCopy();

        await AssertNothingSavedAsync(
            () => CreateSut().CheckOutAsync("00000000", CopyCode, LibrarianId), typeof(NotFoundException));
    }

    [Fact]
    public async Task CheckOutAsync_WhenCodeBelongsToStaff_ThrowsNotFound()
    {
        AddReader(code: "NV001", role: Role.ThuThu);
        AddCopy();

        await AssertNothingSavedAsync(
            () => CreateSut().CheckOutAsync("NV001", CopyCode, LibrarianId), typeof(NotFoundException));
    }

    [Theory]
    [InlineData("", CopyCode)]
    [InlineData(ReaderCode, "   ")]
    public async Task CheckOutAsync_WhenCodeBlank_ThrowsDomainException(string readerCode, string copyId)
    {
        AddReader();
        AddCopy();

        await AssertNothingSavedAsync(
            () => CreateSut().CheckOutAsync(readerCode, copyId, LibrarianId), typeof(DomainException));
    }

    [Fact]
    public async Task GetCirculationReaderAsync_ShowsLoanCountFinesAndBlockedReason()
    {
        UsePolicy(maxBooks: 3);
        AddReader();
        AddLoan(id: 1, dueInDays: 2);
        _fines.Items.Add(new Fine { ReaderId = ReaderId, Amount = 5000m, PaymentStatus = PaymentStatus.ChuaThanhToan });

        var info = await CreateSut().GetCirculationReaderAsync(ReaderCode);

        Assert.Equal("Nguyễn Văn An", info.FullName);
        Assert.Equal(1, info.ActiveLoanCount);
        Assert.Equal(3, info.MaxBooksPerReader);
        Assert.Equal(5000m, info.UnpaidFines);
        Assert.False(info.CanBorrow);
        Assert.Contains("phạt", info.BlockedReason);
    }

[Fact]
public async Task GetUnpaidFinesAsync_ReturnsOnlyUnpaidFinesForRequestedReader()
{
    _fines.Items.Add(new Fine
    {
        ReaderId = ReaderId,
        Amount = 15000m,
        PaymentStatus = PaymentStatus.ChuaThanhToan
    });

    _fines.Items.Add(new Fine
    {
        ReaderId = ReaderId,
        Amount = 20000m,
        PaymentStatus = PaymentStatus.ChuaThanhToan
    });

    // Phiếu đã thanh toán: không được tính
    _fines.Items.Add(new Fine
    {
        ReaderId = ReaderId,
        Amount = 10000m,
        PaymentStatus = PaymentStatus.DaThanhToan
    });

    // Phiếu của độc giả khác: không được tính
    _fines.Items.Add(new Fine
    {
        ReaderId = 99,
        Amount = 30000m,
        PaymentStatus = PaymentStatus.ChuaThanhToan
    });

    var total = await CreateSut().GetUnpaidFinesAsync(ReaderId);

    Assert.Equal(35000m, total);
}
    // ===== Quầy Mượn/Trả: danh sách chờ (Wireframe 04) =====

    /// <summary>Khoản mượn đang mở của một bản sao có trong kho (để quét ra dòng "Trả sách").</summary>
    private Loan AddOpenLoan(int id, Copy copy, int dueInDays, Account reader)
    {
        copy.Status = CopyStatus.DangDuocMuon;
        var loan = new Loan
        {
            Id = id,
            CopyId = copy.Id,
            Copy = copy,
            ReaderId = reader.Id,
            Reader = reader,
            BorrowedAt = _clock.Now.AddDays(dueInDays - 14),
            DueDate = _clock.Today.AddDays(dueInDays),
            Status = dueInDays < 0 ? LoanStatus.QuaHan : LoanStatus.DangMuon
        };
        _loans.Items.Add(loan);
        return loan;
    }

    [Fact]
    public async Task PreviewCirculationAsync_ClassifiesBorrowAndReturnRows()
    {
        UsePolicy(maxLoanDays: 10);
        AddReader();
        var other = AddReader(id: 77, code: "22300999"); // người khác mang sách trả hộ
        AddCopy("LUMS-A-001");
        var borrowed = AddCopy("LUMS-A-002");
        AddOpenLoan(id: 50, borrowed, dueInDays: -3, other);

        var preview = await CreateSut().PreviewCirculationAsync(ReaderCode, new[] { "LUMS-A-001", "LUMS-A-002" });

        var borrow = preview.Items.Single(i => i.CopyId == "LUMS-A-001");
        Assert.Equal(CirculationItemType.Muon, borrow.Type);
        Assert.Equal(_clock.Today.AddDays(10), borrow.DueDate);
        Assert.True(borrow.IsValid);

        var giveBack = preview.Items.Single(i => i.CopyId == "LUMS-A-002");
        Assert.Equal(CirculationItemType.Tra, giveBack.Type);
        Assert.Equal(3, giveBack.OverdueDays);
        Assert.Equal(15000m, giveBack.EstimatedFine);
        Assert.Equal("Nguyễn Văn An", giveBack.BorrowerName);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task PreviewCirculationAsync_LateReturnInSameCart_BlocksBorrowRows()
    {
        var reader = AddReader();
        AddCopy("LUMS-A-001");
        AddOpenLoan(id: 50, AddCopy("LUMS-A-002"), dueInDays: -2, reader);

        var preview = await CreateSut().PreviewCirculationAsync(ReaderCode, new[] { "LUMS-A-002", "LUMS-A-001" });

        Assert.Contains("phát sinh phạt", preview.Items.Single(i => i.CopyId == "LUMS-A-001").Problem);
        Assert.False(preview.CanConfirm);
    }

    [Fact]
    public async Task PreviewCirculationAsync_WithoutReader_ReturnRowsOkButBorrowRowsNeedCard()
    {
        var other = AddReader(id: 77, code: "22300999");
        AddCopy("LUMS-A-001");
        AddOpenLoan(id: 50, AddCopy("LUMS-A-002"), dueInDays: 2, other);

        var preview = await CreateSut().PreviewCirculationAsync(null, new[] { "LUMS-A-001", "LUMS-A-002" });

        Assert.Null(preview.Reader);
        Assert.Contains("Quét thẻ Độc giả", preview.Items.Single(i => i.CopyId == "LUMS-A-001").Problem);
        Assert.True(preview.Items.Single(i => i.CopyId == "LUMS-A-002").IsValid);
    }

    [Fact]
    public async Task PreviewCirculationAsync_MarksRowsBeyondRemainingQuota()
    {
        UsePolicy(maxBooks: 2);
        AddReader();
        AddLoan(id: 1, dueInDays: 5);
        AddCopy("LUMS-A-001", bookId: 6);
        AddCopy("LUMS-A-002", bookId: 7);

        var preview = await CreateSut().PreviewCirculationAsync(ReaderCode, new[] { "LUMS-A-001", "LUMS-A-002" });

        Assert.True(preview.Items[0].IsValid);
        Assert.Contains("mượn thêm 1 cuốn", preview.Items[1].Problem);
    }

    [Fact]
    public async Task PreviewCirculationAsync_SecondCopyOfSameTitleInCart_IsBlocked()
    {
        AddReader();
        AddCopy("LUMS-A-001");
        AddCopy("LUMS-A-002");

        var preview = await CreateSut().PreviewCirculationAsync(ReaderCode, new[] { "LUMS-A-001", "LUMS-A-002" });

        Assert.True(preview.Items[0].IsValid);
        Assert.Contains("bản thứ hai", preview.Items[1].Problem);
    }

    [Fact]
    public async Task PreviewCirculationAsync_ReaderAlreadyHoldsTitle_BlocksAnotherCopy()
    {
        var reader = AddReader();
        AddOpenLoan(id: 50, AddCopy("LUMS-A-001"), dueInDays: 5, reader);
        AddCopy("LUMS-A-002");

        var preview = await CreateSut().PreviewCirculationAsync(ReaderCode, new[] { "LUMS-A-002" });

        Assert.Contains("bản thứ hai", preview.Items[0].Problem);
    }

    [Fact]
    public async Task PreviewCirculationAsync_ReturnAndBorrowSameTitleInOneCart_IsAllowed()
    {
        var reader = AddReader();
        AddOpenLoan(id: 50, AddCopy("LUMS-A-001"), dueInDays: 5, reader);
        AddCopy("LUMS-A-002");

        var preview = await CreateSut().PreviewCirculationAsync(ReaderCode, new[] { "LUMS-A-001", "LUMS-A-002" });

        Assert.All(preview.Items, i => Assert.True(i.IsValid));
    }

    [Fact]
    public async Task PreviewCirculationAsync_OnTimeReturnInSameCart_FreesQuota()
    {
        UsePolicy(maxBooks: 1);
        var reader = AddReader();
        AddOpenLoan(id: 50, AddCopy("LUMS-A-002"), dueInDays: 3, reader);
        AddCopy("LUMS-A-001");

        var preview = await CreateSut().PreviewCirculationAsync(ReaderCode, new[] { "LUMS-A-002", "LUMS-A-001" });

        Assert.True(preview.CanConfirm);
    }

    [Fact]
    public async Task PreviewCirculationAsync_UnknownCopy_FlaggedAndDuplicatesIgnored()
    {
        AddReader();
        AddCopy("LUMS-A-001");

        var preview = await CreateSut().PreviewCirculationAsync(
            ReaderCode, new[] { "LUMS-A-001", " lums-a-001 ", "LUMS-KHONG-CO" });

        Assert.Equal(2, preview.Items.Count);
        var missing = preview.Items.Single(i => i.CopyId == "LUMS-KHONG-CO");
        Assert.False(missing.CopyExists);
        Assert.False(missing.IsValid);
    }

    [Fact]
    public async Task ProcessCirculationAsync_BorrowsAllRowsAndSavesOnce()
    {
        AddReader();
        var c1 = AddCopy("LUMS-A-001", bookId: 6);
        var c2 = AddCopy("LUMS-A-002", bookId: 7);

        var result = await CreateSut().ProcessCirculationAsync(ReaderCode, new[] { "LUMS-A-001", "LUMS-A-002" }, LibrarianId);

        Assert.Equal(2, result.CheckOuts.Count);
        Assert.Equal(2, result.Reader!.ActiveLoanCount);
        Assert.All(new[] { c1, c2 }, c => Assert.Equal(CopyStatus.DangDuocMuon, c.Status));
        Assert.Equal(2, _logs.Items.Count);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task ProcessCirculationAsync_WhenAnyRowInvalid_SavesNothing()
    {
        AddReader();
        var ok = AddCopy("LUMS-A-001");
        AddCopy("LUMS-A-002", CopyStatus.Hong);

        await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().ProcessCirculationAsync(ReaderCode, new[] { "LUMS-A-001", "LUMS-A-002" }, LibrarianId));

        Assert.Equal(CopyStatus.SanSang, ok.Status);
        Assert.Empty(_loans.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task ProcessCirculationAsync_EmptyCart_Throws()
    {
        AddReader();

        await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().ProcessCirculationAsync(ReaderCode, Array.Empty<string>(), LibrarianId));
    }

    [Fact]
    public async Task GetCirculationStatsAsync_CountsTodayTransactionsOverdueAndCollectedFines()
    {
        AddLoan(id: 1, dueInDays: 14);  // mượn hôm nay
        AddLoan(id: 2, dueInDays: -1);  // quá hạn
        _loans.Items.Add(new Loan { Id = 3, BorrowedAt = _clock.Now.AddDays(-20), ReturnedDate = _clock.Today, Status = LoanStatus.DaTra });
        _fines.Items.Add(new Fine { Amount = 20000m, PaymentStatus = PaymentStatus.DaThanhToan, HandledAt = _clock.Now });
        _fines.Items.Add(new Fine { Amount = 9000m, PaymentStatus = PaymentStatus.DaThanhToan, HandledAt = _clock.Now.AddDays(-1) });

        var stats = await CreateSut().GetCirculationStatsAsync();

        Assert.Equal(2, stats.TransactionsToday);
        Assert.Equal(1, stats.OverdueCount);
        Assert.Equal(20000m, stats.FinesCollectedToday);
    }
    // ===== FR-02-02 · CheckInAsync =====

[Fact]
public async Task CheckInAsync_OnTimeReturn_SetsCopyReadyAndSavesOnce()
{
    var reader = AddReader();
    var copy = AddCopy();
    var loan = AddOpenLoan(1, copy, dueInDays: 0, reader);

    var result = await CreateSut().CheckInAsync(CopyCode, LibrarianId);

    Assert.Equal(LoanStatus.DaTra, loan.Status);
    Assert.Equal(_clock.Today, loan.ReturnedDate);
    Assert.Equal(CopyStatus.SanSang, copy.Status);

    Assert.Equal(0, result.OverdueDays);
    Assert.Equal(0m, result.FineAmount);
    Assert.Equal(CopyStatus.SanSang, result.NewCopyStatus);

    Assert.Empty(_fines.Items);
    Assert.Single(_logs.Items);
    Assert.Equal(1, _uow.SaveCount);
}

[Fact]
public async Task CheckInAsync_OverdueReturn_CreatesCorrectFine()
{
    var reader = AddReader();
    var copy = AddCopy();
    var loan = AddOpenLoan(2, copy, dueInDays: -3, reader);
    UsePolicy();

    var result = await CreateSut().CheckInAsync(CopyCode, LibrarianId);

    var fine = Assert.Single(_fines.Items);

    Assert.Equal(LoanStatus.DaTra, loan.Status);
    Assert.Equal(_clock.Today, loan.ReturnedDate);
    Assert.Equal(3, result.OverdueDays);
    Assert.Equal(15000m, result.FineAmount);

    Assert.Equal(loan.Id, fine.LoanId);
    Assert.Equal(CopyCode, fine.CopyId);
    Assert.Equal(ReaderId, fine.ReaderId);
    Assert.Equal(LibrarianId, fine.LibrarianId);
    Assert.Equal(FineType.TreHan, fine.Type);
    Assert.Equal(15000m, fine.Amount);
    Assert.Equal(PaymentStatus.ChuaThanhToan, fine.PaymentStatus);

    Assert.Equal(CopyStatus.SanSang, copy.Status);
    Assert.Equal(1, _uow.SaveCount);
}

[Fact]
public async Task CheckInAsync_WhenFirstReservationReaderIsLocked_SkipsToNextActiveReader()
{
    var reader = AddReader();
    var copy = AddCopy();
    AddOpenLoan(3, copy, dueInDays: 2, reader);
    var locked = AddReader(id: 77, code: "22190022", status: AccountStatus.Khoa);
    var active = AddReader(id: 88, code: "22300789");

    var first = new Reservation
    {
        Id = 1, BookTitleId = copy.BookTitleId, ReaderId = 77, Reader = locked,
        Status = ReservationStatus.DangCho, QueuePosition = 1, ReservedAt = _clock.Now.AddMinutes(-10)
    };
    var second = new Reservation
    {
        Id = 2, BookTitleId = copy.BookTitleId, ReaderId = 88, Reader = active,
        Status = ReservationStatus.DangCho, QueuePosition = 2, ReservedAt = _clock.Now.AddMinutes(-5)
    };
    _reservations.Items.Add(first);
    _reservations.Items.Add(second);

    var result = await CreateSut().CheckInAsync(CopyCode, LibrarianId);

    Assert.Equal(ReservationStatus.DaHuy, first.Status);
    Assert.Contains(_logs.Items, l => l.RelatedObject == "Reservation:1" && l.Action.Contains("không còn hoạt động"));
    Assert.Equal(ReservationStatus.SanSangNhanSach, second.Status);
    Assert.Equal(1, second.QueuePosition);
    Assert.Equal(_clock.Today.AddDays(3), second.HoldUntil);
    Assert.Equal(CopyStatus.DangGiuCho, result.NewCopyStatus);
}

[Fact]
public async Task CheckInAsync_WhenOnlyLockedReaderWaiting_ReleasesCopyAsAvailable()
{
    var reader = AddReader();
    var copy = AddCopy();
    AddOpenLoan(3, copy, dueInDays: 2, reader);
    var locked = AddReader(id: 77, code: "22190022", status: AccountStatus.Khoa);
    var only = new Reservation
    {
        Id = 1, BookTitleId = copy.BookTitleId, ReaderId = 77, Reader = locked,
        Status = ReservationStatus.DangCho, QueuePosition = 1, ReservedAt = _clock.Now.AddMinutes(-10)
    };
    _reservations.Items.Add(only);

    var result = await CreateSut().CheckInAsync(CopyCode, LibrarianId);

    Assert.Equal(ReservationStatus.DaHuy, only.Status);
    Assert.Equal(CopyStatus.SanSang, result.NewCopyStatus);
}

[Fact]
public async Task ProcessCirculationAsync_Borrow_NotifiesReader()
{
    AddReader();
    AddCopy();

    await CreateSut().ProcessCirculationAsync(ReaderCode, new[] { CopyCode }, LibrarianId);

    var n = Assert.Single(_notifications.Items);
    Assert.Equal(ReaderId, n.AccountId);
    Assert.Equal(NotificationType.MuonSach, n.Type);
    Assert.Contains("Hạn trả", n.Message);
}

[Fact]
public async Task CheckInAsync_Overdue_NotifiesReaderAboutFine()
{
    var reader = AddReader();
    var copy = AddCopy();
    AddOpenLoan(3, copy, dueInDays: -3, reader);

    await CreateSut().CheckInAsync(CopyCode, LibrarianId);

    var n = Assert.Single(_notifications.Items);
    Assert.Equal(ReaderId, n.AccountId);
    Assert.Equal(NotificationType.PhieuPhat, n.Type);
    Assert.Contains("15.000đ", n.Message);
}

[Fact]
public async Task CheckInAsync_OnTime_DoesNotNotifyAboutFine()
{
    var reader = AddReader();
    var copy = AddCopy();
    AddOpenLoan(3, copy, dueInDays: 2, reader);

    await CreateSut().CheckInAsync(CopyCode, LibrarianId);

    Assert.Empty(_notifications.Items);
}

[Fact]
public async Task CheckInAsync_WhenReservationPending_NotifiesFirstReaderThatBookIsReady()
{
    var reader = AddReader();
    var copy = AddCopy();
    AddOpenLoan(3, copy, dueInDays: 2, reader);
    _reservations.Items.Add(new Reservation
    {
        Id = 1, BookTitleId = copy.BookTitleId, BookTitle = copy.BookTitle, ReaderId = 77,
        Status = ReservationStatus.DangCho, QueuePosition = 1, ReservedAt = _clock.Now.AddMinutes(-10)
    });

    await CreateSut().CheckInAsync(CopyCode, LibrarianId);

    var n = Assert.Single(_notifications.Items);
    Assert.Equal(77, n.AccountId);
    Assert.Equal(NotificationType.SachSanSang, n.Type);
    Assert.Equal(NotificationFactory.ReservationsUrl, n.Url);
    Assert.Contains(_clock.Today.AddDays(3).ToString("dd/MM/yyyy"), n.Message);
}

[Fact]
public async Task CheckInAsync_WhenReservationPending_HoldsCopyForFirstReader()
{
    var reader = AddReader();
    var copy = AddCopy();
    AddOpenLoan(3, copy, dueInDays: 2, reader);

    var first = new Reservation
    {
        Id = 1,
        BookTitleId = copy.BookTitleId,
        ReaderId = 77,
        Status = ReservationStatus.DangCho,
        QueuePosition = 1,
        ReservedAt = _clock.Now.AddMinutes(-10)
    };

    var second = new Reservation
    {
        Id = 2,
        BookTitleId = copy.BookTitleId,
        ReaderId = 88,
        Status = ReservationStatus.DangCho,
        QueuePosition = 2,
        ReservedAt = _clock.Now.AddMinutes(-5)
    };

    _reservations.Items.Add(first);
    _reservations.Items.Add(second);

    var result = await CreateSut().CheckInAsync(CopyCode, LibrarianId);

    Assert.Equal(ReservationStatus.SanSangNhanSach, first.Status);
    Assert.Equal(_clock.Today.AddDays(3), first.HoldUntil);

    Assert.Equal(ReservationStatus.DangCho, second.Status);
    Assert.Equal(CopyStatus.DangGiuCho, copy.Status);
    Assert.Equal(CopyStatus.DangGiuCho, result.NewCopyStatus);

    Assert.Equal(1, _uow.SaveCount);
}

[Fact]
public async Task CheckInAsync_WhenNoOpenLoan_ThrowsNotFoundAndDoesNotSave()
{
    await AssertNothingSavedAsync(
        () => CreateSut().CheckInAsync(CopyCode, LibrarianId),
        typeof(NotFoundException));
}

[Fact]
public async Task CheckInAsync_WhenBarcodeIsBlank_ThrowsDomainException()
{
    await AssertNothingSavedAsync(
        () => CreateSut().CheckInAsync("   ", LibrarianId),
        typeof(DomainException));
}

    // ===== FR-01-05: hàng chờ đặt trước khi trả / mượn sách =====

    private Reservation AddReservation(
        int id, int readerId, int bookId, ReservationStatus status, int queuePosition, int minutesAgo)
    {
        var r = new Reservation
        {
            Id = id, ReaderId = readerId, BookTitleId = bookId, Status = status,
            QueuePosition = queuePosition, ReservedAt = _clock.Now.AddMinutes(-minutesAgo)
        };
        _reservations.Items.Add(r);
        return r;
    }

    [Fact]
    public async Task CheckInAsync_WhenReservationPromoted_RenumbersRemainingQueue()
    {
        var reader = AddReader();
        var copy = AddCopy();
        AddOpenLoan(3, copy, dueInDays: 2, reader);
        var first = AddReservation(1, 77, copy.BookTitleId, ReservationStatus.DangCho, 1, minutesAgo: 30);
        var second = AddReservation(2, 88, copy.BookTitleId, ReservationStatus.DangCho, 2, minutesAgo: 20);
        var third = AddReservation(3, 99, copy.BookTitleId, ReservationStatus.DangCho, 3, minutesAgo: 10);

        await CreateSut().CheckInAsync(CopyCode, LibrarianId);

        Assert.Equal(ReservationStatus.SanSangNhanSach, first.Status);
        Assert.Equal(1, second.QueuePosition);
        Assert.Equal(2, third.QueuePosition);
    }

    [Fact]
    public async Task ProcessCirculationAsync_ReturningTwoCopiesOfSameTitle_HoldsOnePerReservation()
    {
        UsePolicy();
        var reader = AddReader();
        var a = AddCopy("LUMS-A-001");
        var b = AddCopy("LUMS-A-002");
        AddOpenLoan(1, a, dueInDays: 2, reader);
        AddOpenLoan(2, b, dueInDays: 2, reader);
        var first = AddReservation(1, 77, a.BookTitleId, ReservationStatus.DangCho, 1, minutesAgo: 30);
        var second = AddReservation(2, 88, a.BookTitleId, ReservationStatus.DangCho, 2, minutesAgo: 20);
        var third = AddReservation(3, 99, a.BookTitleId, ReservationStatus.DangCho, 3, minutesAgo: 10);

        await CreateSut().ProcessCirculationAsync(null, new[] { "LUMS-A-001", "LUMS-A-002" }, LibrarianId);

        Assert.Equal(ReservationStatus.SanSangNhanSach, first.Status);
        Assert.Equal(ReservationStatus.SanSangNhanSach, second.Status);
        Assert.Equal(ReservationStatus.DangCho, third.Status);
        Assert.Equal(1, third.QueuePosition);
        Assert.Equal(CopyStatus.DangGiuCho, a.Status);
        Assert.Equal(CopyStatus.DangGiuCho, b.Status);
    }

    [Fact]
    public async Task CheckOutAsync_AvailableCopy_WhileReaderIsWaitingInQueue_CompletesReservationAndRenumbers()
    {
        UsePolicy();
        AddReader();
        var copy = AddCopy();
        var mine = AddReservation(1, ReaderId, copy.BookTitleId, ReservationStatus.DangCho, 1, minutesAgo: 30);
        var other = AddReservation(2, 88, copy.BookTitleId, ReservationStatus.DangCho, 2, minutesAgo: 20);

        await CreateSut().CheckOutAsync(ReaderCode, CopyCode, LibrarianId);

        Assert.Equal(ReservationStatus.DaHoanTat, mine.Status);
        Assert.Equal(1, other.QueuePosition);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task CheckOutAsync_AvailableCopy_WhileAnotherCopyHeldForReader_PassesHoldToNextInQueue()
    {
        UsePolicy();
        AddReader();
        var available = AddCopy("LUMS-A-001");
        var held = AddCopy("LUMS-A-002", CopyStatus.DangGiuCho);
        var mine = AddReservation(1, ReaderId, available.BookTitleId, ReservationStatus.SanSangNhanSach, 1, minutesAgo: 30);
        var next = AddReservation(2, 88, available.BookTitleId, ReservationStatus.DangCho, 2, minutesAgo: 20);

        await CreateSut().CheckOutAsync(ReaderCode, "LUMS-A-001", LibrarianId);

        Assert.Equal(ReservationStatus.DaHoanTat, mine.Status);
        Assert.Equal(ReservationStatus.SanSangNhanSach, next.Status);
        Assert.Equal(_clock.Today.AddDays(Reservation.HoldDays), next.HoldUntil);
        Assert.Equal(CopyStatus.DangDuocMuon, available.Status);
        Assert.Equal(CopyStatus.DangGiuCho, held.Status);
    }

    [Fact]
    public async Task CheckOutAsync_AvailableCopy_WhileAnotherCopyHeldForReader_NoQueue_ReleasesHeldCopy()
    {
        UsePolicy();
        AddReader();
        var available = AddCopy("LUMS-A-001");
        var held = AddCopy("LUMS-A-002", CopyStatus.DangGiuCho);
        var mine = AddReservation(1, ReaderId, available.BookTitleId, ReservationStatus.SanSangNhanSach, 1, minutesAgo: 30);

        await CreateSut().CheckOutAsync(ReaderCode, "LUMS-A-001", LibrarianId);

        Assert.Equal(ReservationStatus.DaHoanTat, mine.Status);
        Assert.Equal(CopyStatus.SanSang, held.Status);
    }

    // ===== Ảnh bìa / ảnh đại diện trong DTO =====

    [Fact]
    public async Task GetActiveLoansAsync_IncludesCoverImage()
    {
        _policies.Items.Add(new PolicyConfiguration { MaxLoanDays = 14, MaxBooksPerReader = 5, FinePerDay = 5000 });
        var loan = AddLoan(id: 1, dueInDays: 3);
        loan.Copy.BookTitle.CoverImage = "/uploads/books/c.jpg";

        var row = Assert.Single(await CreateSut().GetActiveLoansAsync(ReaderId));

        Assert.Equal("/uploads/books/c.jpg", row.CoverImage);
    }

    [Fact]
    public async Task GetCirculationReaderAsync_IncludesAvatarImage()
    {
        UsePolicy();
        AddReader().AvatarImage = "/uploads/avatars/r.png";

        var reader = await CreateSut().GetCirculationReaderAsync(ReaderCode);

        Assert.Equal("/uploads/avatars/r.png", reader.AvatarImage);
    }
}
