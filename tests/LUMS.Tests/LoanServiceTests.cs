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
    private readonly FakeClock _clock = new(new DateTime(2026, 10, 12, 9, 0, 0));
    private readonly FakeAccountRepository _accounts = new();
    private readonly FakeBookRepository _books = new();
    private readonly FakeFineRepository _fines = new();

    private LoanService CreateSut() =>
        new(_loans, _reservations, _policies, _logs, _uow, _clock, _accounts, _books, _fines);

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
}
