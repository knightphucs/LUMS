using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>FR-01-05 / UC-01-05: đặt trước và hủy đặt trước sách.</summary>
public class ReservationServiceTests
{
    private const int ReaderId = 10;
    private const int OtherReaderId = 20;
    private const int BookId = 1;

    private readonly FakeReservationRepository _reservations = new();
    private readonly FakeBookRepository _books = new();
    private readonly FakeLoanRepository _loans = new();
    private readonly FakePolicyRepository _policies = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 15, 9, 0, 0));

    private ReservationService CreateSut() =>
        new(_reservations, _books, _loans, _policies, _logs, _uow, _clock, _notifications);

    /// <summary>Thêm đầu sách với các bản sao theo trạng thái cho trước.</summary>
    private BookTitle AddBook(int id, params CopyStatus[] copies)
    {
        var book = new BookTitle { Id = id, Title = $"Sách {id}" };
        for (var i = 0; i < copies.Length; i++)
        {
            book.Copies.Add(new Copy { Id = $"LUMS-{id}-00{i + 1}", BookTitleId = id, BookTitle = book, Status = copies[i] });
        }

        _books.Items.Add(book);
        return book;
    }

    private Reservation AddReservation(
        int id, int readerId, int bookId, ReservationStatus status, int queuePosition = 1, int minutesAgo = 60)
    {
        var book = _books.Items.FirstOrDefault(b => b.Id == bookId) ?? new BookTitle { Id = bookId, Title = $"Sách {bookId}" };
        var r = new Reservation
        {
            Id = id,
            ReaderId = readerId,
            BookTitleId = bookId,
            BookTitle = book,
            Status = status,
            QueuePosition = queuePosition,
            ReservedAt = _clock.Now.AddMinutes(-minutesAgo)
        };
        _reservations.Items.Add(r);
        return r;
    }

    // ===================== SearchAsync (Thủ thư xem đặt trước) =====================

    private Reservation AddReservationFor(Account reader, int id, int bookId, ReservationStatus status, int minutesAgo)
    {
        var r = AddReservation(id, reader.Id, bookId, status, minutesAgo: minutesAgo);
        r.Reader = reader;
        return r;
    }

    private static Account Reader(int id, string code) =>
        new() { Id = id, Code = code, Email = $"{code}@sinhvien.edu.vn", FullName = $"Độc giả {code}" };

    [Fact]
    public async Task SearchAsync_ByReaderCode_ReturnsOnlyThatReadersActiveReservations_NewestFirst()
    {
        var a = Reader(ReaderId, "22300123");
        var b = Reader(OtherReaderId, "22300456");
        AddReservationFor(a, 1, 1, ReservationStatus.DangCho, minutesAgo: 120);
        AddReservationFor(a, 2, 2, ReservationStatus.SanSangNhanSach, minutesAgo: 30);
        AddReservationFor(a, 3, 3, ReservationStatus.DaHuy, minutesAgo: 10);
        AddReservationFor(b, 4, 1, ReservationStatus.DangCho, minutesAgo: 5);

        var result = await CreateSut().SearchAsync("22300123");

        Assert.Equal(new[] { 2, 1 }, result.Select(r => r.Id));
        Assert.All(result, r => Assert.Equal("22300123", r.ReaderCode));
    }

    [Fact]
    public async Task SearchAsync_ByEmail_Matches()
    {
        var a = Reader(ReaderId, "22300123");
        AddReservationFor(a, 1, 1, ReservationStatus.DangCho, minutesAgo: 10);

        var result = await CreateSut().SearchAsync("22300123@sinhvien.edu.vn");

        Assert.Single(result);
    }

    [Fact]
    public async Task SearchAsync_ActiveOnlyFalse_IncludesCancelledAndCompleted()
    {
        var a = Reader(ReaderId, "22300123");
        AddReservationFor(a, 1, 1, ReservationStatus.DaHuy, minutesAgo: 20);
        AddReservationFor(a, 2, 2, ReservationStatus.DaHoanTat, minutesAgo: 10);

        Assert.Empty(await CreateSut().SearchAsync("22300123"));
        Assert.Equal(2, (await CreateSut().SearchAsync("22300123", activeOnly: false)).Count);
    }

    [Fact]
    public async Task SearchAsync_BlankCode_ReturnsEveryReader_UnknownCode_ReturnsEmpty()
    {
        AddReservationFor(Reader(ReaderId, "22300123"), 1, 1, ReservationStatus.DangCho, minutesAgo: 20);
        AddReservationFor(Reader(OtherReaderId, "22300456"), 2, 1, ReservationStatus.DangCho, minutesAgo: 10);

        Assert.Equal(2, (await CreateSut().SearchAsync(null)).Count);
        Assert.Equal(2, (await CreateSut().SearchAsync("  ")).Count);
        Assert.Empty(await CreateSut().SearchAsync("khong-ton-tai"));
    }

    // ===================== ReserveAsync =====================

    [Fact]
    public async Task ReserveAsync_AllCopiesBorrowed_CreatesPendingAtEndOfQueue_LogsAndSavesOnce()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon, CopyStatus.DangGiuCho);
        AddReservation(1, OtherReaderId, BookId, ReservationStatus.DangCho, queuePosition: 1);

        var result = await CreateSut().ReserveAsync(ReaderId, BookId);

        Assert.Equal(ReservationStatus.DangCho, result.Status);
        Assert.Equal(2, result.QueuePosition);
        Assert.Equal(BookId, result.BookTitleId);
        Assert.Equal("Sách 1", result.BookTitle);
        Assert.Equal(_clock.Now, result.ReservedAt);
        var saved = Assert.Single(_reservations.Items, r => r.ReaderId == ReaderId);
        Assert.Equal(result.Id, saved.Id);
        var log = Assert.Single(_logs.Items);
        Assert.Equal(ReaderId, log.AccountId);
        Assert.Contains("Đặt trước", log.Action);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task ReserveAsync_EmptyQueue_GetsFirstPosition()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon);

        var result = await CreateSut().ReserveAsync(ReaderId, BookId);

        Assert.Equal(1, result.QueuePosition);
    }

    [Fact]
    public async Task ReserveAsync_QueueWithGapsAfterCheckIn_RenumbersAndAppends()
    {
        // Khi trả sách, lượt hạng 1 chuyển "Sẵn sàng nhận sách" nhưng các lượt sau giữ hạng cũ (2, 3).
        AddBook(BookId, CopyStatus.DangGiuCho, CopyStatus.DangDuocMuon);
        AddReservation(1, 31, BookId, ReservationStatus.SanSangNhanSach, queuePosition: 1, minutesAgo: 300);
        var b = AddReservation(2, 32, BookId, ReservationStatus.DangCho, queuePosition: 2, minutesAgo: 200);
        var c = AddReservation(3, 33, BookId, ReservationStatus.DangCho, queuePosition: 3, minutesAgo: 100);

        var result = await CreateSut().ReserveAsync(ReaderId, BookId);

        Assert.Equal(1, b.QueuePosition);
        Assert.Equal(2, c.QueuePosition);
        Assert.Equal(3, result.QueuePosition);
    }

    [Fact]
    public async Task ReserveAsync_AtMaxReservations_ThrowsWithReason_AndDoesNotSave()
    {
        _policies.Items.Add(new PolicyConfiguration { MaxLoanDays = 14, MaxBooksPerReader = 5, MaxReservations = 2 });
        AddBook(BookId, CopyStatus.DangDuocMuon);
        AddBook(2, CopyStatus.DangDuocMuon);
        AddBook(3, CopyStatus.DangDuocMuon);
        AddReservation(1, ReaderId, 2, ReservationStatus.DangCho);
        AddReservation(2, ReaderId, 3, ReservationStatus.SanSangNhanSach);

        var ex = await Assert.ThrowsAsync<DomainException>(() => CreateSut().ReserveAsync(ReaderId, BookId));

        Assert.Contains("tối đa (2 lượt)", ex.Message);
        Assert.Equal(2, _reservations.Items.Count);
        Assert.Empty(_logs.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task ReserveAsync_FinishedReservationsDoNotCountTowardsMax()
    {
        _policies.Items.Add(new PolicyConfiguration { MaxReservations = 1 });
        AddBook(BookId, CopyStatus.DangDuocMuon);
        AddReservation(1, ReaderId, 2, ReservationStatus.DaHuy);
        AddReservation(2, ReaderId, 3, ReservationStatus.DaHoanTat);

        var result = await CreateSut().ReserveAsync(ReaderId, BookId);

        Assert.Equal(ReservationStatus.DangCho, result.Status);
    }

    [Fact]
    public async Task ReserveAsync_NoPolicyConfigured_UsesDefaultMaxOf3()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon);
        for (var i = 1; i <= 3; i++)
        {
            AddBook(10 + i, CopyStatus.DangDuocMuon);
            AddReservation(i, ReaderId, 10 + i, ReservationStatus.DangCho);
        }

        var ex = await Assert.ThrowsAsync<DomainException>(() => CreateSut().ReserveAsync(ReaderId, BookId));

        Assert.Contains("tối đa (3 lượt)", ex.Message);
    }

    [Fact]
    public async Task ReserveAsync_WhenCopyAvailable_Throws()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon, CopyStatus.SanSang);

        var ex = await Assert.ThrowsAsync<DomainException>(() => CreateSut().ReserveAsync(ReaderId, BookId));

        Assert.Contains("còn bản sao sẵn sàng", ex.Message);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Theory]
    [InlineData()]
    [InlineData(CopyStatus.Hong, CopyStatus.Mat)]
    public async Task ReserveAsync_WhenNoCopyInCirculation_Throws(params CopyStatus[] copies)
    {
        AddBook(BookId, copies);

        await Assert.ThrowsAsync<DomainException>(() => CreateSut().ReserveAsync(ReaderId, BookId));
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task ReserveAsync_AlreadyReservedSameBook_Throws()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon);
        AddReservation(1, ReaderId, BookId, ReservationStatus.DangCho);

        var ex = await Assert.ThrowsAsync<DomainException>(() => CreateSut().ReserveAsync(ReaderId, BookId));

        Assert.Contains("đã đặt trước sách này", ex.Message);
        Assert.Single(_reservations.Items);
    }

    [Fact]
    public async Task ReserveAsync_ReaderIsBorrowingThisBook_Throws()
    {
        var book = AddBook(BookId, CopyStatus.DangDuocMuon);
        _loans.Items.Add(new Loan
        {
            Id = 1, ReaderId = ReaderId, CopyId = book.Copies.First().Id, Copy = book.Copies.First(),
            DueDate = _clock.Today.AddDays(5), Status = LoanStatus.DangMuon
        });

        var ex = await Assert.ThrowsAsync<DomainException>(() => CreateSut().ReserveAsync(ReaderId, BookId));

        Assert.Contains("đang mượn", ex.Message);
    }

    [Fact]
    public async Task ReserveAsync_UnknownBook_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().ReserveAsync(ReaderId, 999));
    }

    [Fact]
    public async Task GetReserveBlockedReasonAsync_ReturnsNullWhenAllowed_AndReasonWhenBlocked()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon);
        AddBook(2, CopyStatus.SanSang);

        Assert.Null(await CreateSut().GetReserveBlockedReasonAsync(ReaderId, BookId));
        Assert.Contains("còn bản sao sẵn sàng", await CreateSut().GetReserveBlockedReasonAsync(ReaderId, 2));
        Assert.Equal(0, _uow.SaveCount);
    }

    // ===================== CancelAsync =====================

    [Fact]
    public async Task CancelAsync_Pending_MarksCancelled_RenumbersQueue_LogsAndSavesOnce()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon);
        var a = AddReservation(1, 31, BookId, ReservationStatus.DangCho, queuePosition: 1, minutesAgo: 300);
        var mine = AddReservation(2, ReaderId, BookId, ReservationStatus.DangCho, queuePosition: 2, minutesAgo: 200);
        var c = AddReservation(3, 33, BookId, ReservationStatus.DangCho, queuePosition: 3, minutesAgo: 100);

        await CreateSut().CancelAsync(2, ReaderId);

        Assert.Equal(ReservationStatus.DaHuy, mine.Status);
        Assert.Equal(1, a.QueuePosition);
        Assert.Equal(2, c.QueuePosition);
        var log = Assert.Single(_logs.Items);
        Assert.Equal("Reservation:2", log.RelatedObject);
        Assert.Contains("Hủy đặt trước", log.Action);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task CancelAsync_ReadyForPickup_PassesHoldToNextInQueue()
    {
        var book = AddBook(BookId, CopyStatus.DangGiuCho);
        var mine = AddReservation(1, ReaderId, BookId, ReservationStatus.SanSangNhanSach, queuePosition: 1, minutesAgo: 300);
        mine.HoldUntil = _clock.Today.AddDays(2);
        var next = AddReservation(2, 32, BookId, ReservationStatus.DangCho, queuePosition: 2, minutesAgo: 200);
        var last = AddReservation(3, 33, BookId, ReservationStatus.DangCho, queuePosition: 3, minutesAgo: 100);

        await CreateSut().CancelAsync(1, ReaderId);

        Assert.Equal(ReservationStatus.DaHuy, mine.Status);
        Assert.Null(mine.HoldUntil);
        Assert.Equal(ReservationStatus.SanSangNhanSach, next.Status);
        Assert.Equal(_clock.Today.AddDays(Reservation.HoldDays), next.HoldUntil);
        Assert.Equal(1, last.QueuePosition);
        Assert.Equal(CopyStatus.DangGiuCho, book.Copies.Single().Status);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task CancelAsync_ReadyForPickup_NoQueue_ReleasesHeldCopy()
    {
        var book = AddBook(BookId, CopyStatus.DangDuocMuon, CopyStatus.DangGiuCho);
        AddReservation(1, ReaderId, BookId, ReservationStatus.SanSangNhanSach);

        await CreateSut().CancelAsync(1, ReaderId);

        Assert.Equal(CopyStatus.DangDuocMuon, book.Copies.ElementAt(0).Status);
        Assert.Equal(CopyStatus.SanSang, book.Copies.ElementAt(1).Status);
        Assert.Contains("trở lại Sẵn sàng", _logs.Items.Single().Action);
    }

    [Fact]
    public async Task CancelAsync_OtherReadersReservation_ThrowsForbidden_AndDoesNotSave()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon);
        var r = AddReservation(1, OtherReaderId, BookId, ReservationStatus.DangCho);

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateSut().CancelAsync(1, ReaderId));

        Assert.Equal(ReservationStatus.DangCho, r.Status);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Theory]
    [InlineData(ReservationStatus.DaHuy)]
    [InlineData(ReservationStatus.DaHoanTat)]
    public async Task CancelAsync_AlreadyFinished_Throws(ReservationStatus status)
    {
        AddBook(BookId, CopyStatus.DangDuocMuon);
        AddReservation(1, ReaderId, BookId, status);

        await Assert.ThrowsAsync<DomainException>(() => CreateSut().CancelAsync(1, ReaderId));
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task CancelAsync_Unknown_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().CancelAsync(42, ReaderId));
    }

    // ===================== GetMyReservationsAsync =====================

    [Fact]
    public async Task GetMyReservationsAsync_ReturnsOnlyActiveOwnReservations()
    {
        AddBook(BookId, CopyStatus.DangDuocMuon);
        AddReservation(1, ReaderId, BookId, ReservationStatus.DangCho);
        AddReservation(2, ReaderId, BookId, ReservationStatus.DaHuy);
        AddReservation(3, OtherReaderId, BookId, ReservationStatus.DangCho);

        var list = await CreateSut().GetMyReservationsAsync(ReaderId);

        var item = Assert.Single(list);
        Assert.Equal(1, item.Id);
        Assert.Equal("Sách 1", item.BookTitle);
    }
}
