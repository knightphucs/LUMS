using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>FR-01-05: lượt "Sẵn sàng nhận sách" quá hạn giữ chỗ thì hết hiệu lực và nhả bản sao.</summary>
public class ReservationHoldExpiryTests
{
    private const int BookId = 1;

    private readonly FakeReservationRepository _reservations = new();
    private readonly FakeBookRepository _books = new();
    private readonly FakeSystemLogRepository _logs = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 14, 9, 0, 0));

    private ReservationService CreateSut() =>
        new(_reservations, _books, new FakeLoanRepository(), new FakePolicyRepository(), _logs, _uow, _clock, _notifications);

    private BookTitle AddBook(params CopyStatus[] copies)
    {
        var book = new BookTitle { Id = BookId, Title = "Sách 1" };
        for (var i = 0; i < copies.Length; i++)
        {
            book.Copies.Add(new Copy { Id = $"LUMS-1-00{i + 1}", BookTitleId = BookId, BookTitle = book, Status = copies[i] });
        }

        _books.Items.Add(book);
        return book;
    }

    private Reservation AddReservation(
        int id, int readerId, ReservationStatus status, int queuePosition = 1, DateOnly? holdUntil = null)
    {
        var r = new Reservation
        {
            Id = id,
            ReaderId = readerId,
            BookTitleId = BookId,
            BookTitle = _books.Items.Single(),
            Status = status,
            QueuePosition = queuePosition,
            HoldUntil = holdUntil,
            ReservedAt = _clock.Now.AddDays(-10 + id)
        };
        _reservations.Items.Add(r);
        return r;
    }

    [Fact]
    public async Task ExpireOverdueHolds_NoQueue_CancelsReservationAndReturnsCopyToReady()
    {
        var book = AddBook(CopyStatus.DangGiuCho);
        var reservation = AddReservation(1, 10, ReservationStatus.SanSangNhanSach, holdUntil: _clock.Today.AddDays(-1));

        var count = await CreateSut().ExpireOverdueHoldsAsync();

        Assert.Equal(1, count);
        Assert.Equal(ReservationStatus.DaHuy, reservation.Status);
        Assert.Null(reservation.HoldUntil);
        Assert.Equal(CopyStatus.SanSang, book.Copies.Single().Status);
        Assert.Equal(1, _uow.SaveCount);
        var log = Assert.Single(_logs.Items);
        Assert.Equal(10, log.AccountId);
        Assert.Contains("Hết hạn giữ chỗ", log.Action);
    }

    [Fact]
    public async Task ExpireOverdueHolds_WithQueue_PromotesNextReaderAndKeepsCopyHeld()
    {
        var book = AddBook(CopyStatus.DangGiuCho);
        AddReservation(1, 10, ReservationStatus.SanSangNhanSach, holdUntil: _clock.Today.AddDays(-1));
        var next = AddReservation(2, 20, ReservationStatus.DangCho, queuePosition: 1);
        var after = AddReservation(3, 30, ReservationStatus.DangCho, queuePosition: 2);

        await CreateSut().ExpireOverdueHoldsAsync();

        Assert.Equal(ReservationStatus.SanSangNhanSach, next.Status);
        Assert.Equal(_clock.Today.AddDays(Reservation.HoldDays), next.HoldUntil);
        Assert.Equal(1, after.QueuePosition);
        Assert.Equal(CopyStatus.DangGiuCho, book.Copies.Single().Status);
    }

    [Fact]
    public async Task ExpireOverdueHolds_NotifiesExpiredReaderAndNextReader()
    {
        AddBook(CopyStatus.DangGiuCho);
        AddReservation(1, 10, ReservationStatus.SanSangNhanSach, holdUntil: _clock.Today.AddDays(-1));
        AddReservation(2, 20, ReservationStatus.DangCho, queuePosition: 1);

        await CreateSut().ExpireOverdueHoldsAsync();

        Assert.Contains(_notifications.Items, n => n.AccountId == 10 && n.Type == NotificationType.HetHanGiuCho);
        Assert.Contains(_notifications.Items, n => n.AccountId == 20 && n.Type == NotificationType.SachSanSang);
    }

    [Fact]
    public async Task ExpireOverdueHolds_HoldUntilTodayOrLater_IsLeftAlone()
    {
        AddBook(CopyStatus.DangGiuCho);
        var onLastDay = AddReservation(1, 10, ReservationStatus.SanSangNhanSach, holdUntil: _clock.Today);

        var count = await CreateSut().ExpireOverdueHoldsAsync();

        Assert.Equal(0, count);
        Assert.Equal(ReservationStatus.SanSangNhanSach, onLastDay.Status);
        Assert.Equal(0, _uow.SaveCount);
        Assert.Empty(_logs.Items);
    }

    [Fact]
    public async Task ExpireOverdueHolds_WaitingReservations_AreNotTouched()
    {
        AddBook(CopyStatus.DangDuocMuon);
        var waiting = AddReservation(1, 10, ReservationStatus.DangCho);

        var count = await CreateSut().ExpireOverdueHoldsAsync();

        Assert.Equal(0, count);
        Assert.Equal(ReservationStatus.DangCho, waiting.Status);
    }
}
