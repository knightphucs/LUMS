using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>Đặt trước sách (UC-01-05 / FR-01-05).</summary>
public class ReservationService : IReservationService
{
    /// <summary>Số lượt tối đa trả về cho Thủ thư mỗi lần xem (giống danh sách phiếu phạt).</summary>
    private const int SearchLimit = 100;

    /// <summary>Số lượt tối đa trên trang hàng chờ của Thủ thư.</summary>
    public const int QueueViewLimit = 500;

    private readonly IReservationRepository _reservations;
    private readonly IBookRepository _books;
    private readonly ILoanRepository _loans;
    private readonly IPolicyRepository _policies;
    private readonly ISystemLogRepository _logs;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly INotificationRepository _notifications;

    public ReservationService(
        IReservationRepository reservations,
        IBookRepository books,
        ILoanRepository loans,
        IPolicyRepository policies,
        ISystemLogRepository logs,
        IUnitOfWork uow,
        IClock clock,
        INotificationRepository notifications)
    {
        _notifications = notifications;
        _reservations = reservations;
        _books = books;
        _loans = loans;
        _policies = policies;
        _logs = logs;
        _uow = uow;
        _clock = clock;
    }

    public async Task<IReadOnlyList<ReservationDto>> GetMyReservationsAsync(int readerId, CancellationToken ct = default)
    {
        var items = await _reservations.GetActiveByReaderAsync(readerId, ct);
        return items.Select(r => ToDto(r, r.BookTitle.Title)).ToList();
    }

    public async Task<IReadOnlyList<StaffReservationDto>> SearchAsync(
        string? readerCode, bool activeOnly = true, CancellationToken ct = default)
    {
        var items = await _reservations.SearchAsync(readerCode?.Trim(), activeOnly, SearchLimit, ct);
        return items
            .Select(r => new StaffReservationDto(
                r.Id, r.BookTitleId, r.BookTitle.Title, r.Reader.Code, r.Reader.FullName,
                r.Status, r.QueuePosition, r.ReservedAt, r.HoldUntil))
            .ToList();
    }

    public async Task<ReservationQueueListDto> GetQueuesAsync(
        string? titleKeyword, string? readerCode, CancellationToken ct = default)
    {
        // Lấy dư một lượt để biết danh sách có bị cắt hay không.
        var items = await _reservations.GetActiveQueuesAsync(
            titleKeyword?.Trim(), readerCode?.Trim(), QueueViewLimit + 1, ct);

        var queues = items
            .Take(QueueViewLimit)
            .GroupBy(r => r.BookTitleId)
            .Select(g => new ReservationQueueDto(
                g.Key,
                g.First().BookTitle.Title,
                g.Select(r => new StaffReservationDto(
                        r.Id, r.BookTitleId, r.BookTitle.Title, r.Reader.Code, r.Reader.FullName,
                        r.Status, r.QueuePosition, r.ReservedAt, r.HoldUntil))
                    .ToList()))
            .ToList();

        return new ReservationQueueListDto(queues, items.Count > QueueViewLimit);
    }

    public async Task<string?> GetReserveBlockedReasonAsync(int readerId, int bookTitleId, CancellationToken ct = default) =>
        (await EvaluateAsync(readerId, bookTitleId, ct)).Reason;

    public async Task<ReservationDto> ReserveAsync(int readerId, int bookTitleId, CancellationToken ct = default)
    {
        var (book, reason) = await EvaluateAsync(readerId, bookTitleId, ct);
        if (reason is not null)
        {
            throw new DomainException(reason);
        }

        var queue = await ReservationQueue.LoadPendingAsync(_reservations, bookTitleId, ct);
        ReservationQueue.Renumber(queue);

        var reservation = new Reservation
        {
            BookTitleId = bookTitleId,
            ReaderId = readerId,
            ReservedAt = _clock.Now,
            QueuePosition = queue.Count + 1,
            Status = ReservationStatus.DangCho
        };
        await _reservations.AddAsync(reservation, ct);

        await _logs.AddAsync(new SystemLog
        {
            AccountId = readerId,
            Action = $"Đặt trước sách \"{book.Title}\" (hạng {reservation.QueuePosition} trong hàng chờ)",
            RelatedObject = $"BookTitle:{bookTitleId}",
            Timestamp = _clock.Now
        }, ct);

        await _uow.SaveChangesAsync(ct);

        return ToDto(reservation, book.Title);
    }

    public async Task CancelAsync(int reservationId, int readerId, CancellationToken ct = default)
    {
        var reservation = await _reservations.GetForUpdateAsync(reservationId, ct)
                          ?? throw new NotFoundException("Không tìm thấy lượt đặt trước.");

        if (reservation.ReaderId != readerId)
        {
            throw new ForbiddenException("Đây không phải lượt đặt trước của bạn.");
        }

        if (!reservation.IsActive)
        {
            throw new DomainException("Lượt đặt trước này đã kết thúc (đã hủy hoặc đã nhận sách), không thể hủy.");
        }

        var wasHolding = reservation.Status == ReservationStatus.SanSangNhanSach;
        reservation.Status = ReservationStatus.DaHuy;
        reservation.HoldUntil = null;

        // Lượt đang giữ bản sao → bản sao chuyển cho người kế tiếp (hoặc về "Sẵn sàng"); sau đó đánh lại hạng.
        var note = wasHolding
            ? await ReservationQueue.ReleaseHoldAsync(_reservations, _books, reservation.BookTitleId, _clock.Today, ct, Audit())
            : string.Empty;
        await ReservationQueue.RenumberAsync(_reservations, reservation.BookTitleId, ct);

        await _logs.AddAsync(new SystemLog
        {
            AccountId = readerId,
            Action = $"Hủy đặt trước sách \"{reservation.BookTitle?.Title}\"{note}",
            RelatedObject = $"Reservation:{reservation.Id}",
            Timestamp = _clock.Now
        }, ct);

        await _uow.SaveChangesAsync(ct);
    }

    public async Task<int> ExpireOverdueHoldsAsync(CancellationToken ct = default)
    {
        var today = _clock.Today;
        var expired = await _reservations.GetExpiredHoldsAsync(today, ct);
        if (expired.Count == 0)
        {
            return 0;
        }

        foreach (var reservation in expired)
        {
            reservation.Status = ReservationStatus.DaHuy;
            reservation.HoldUntil = null;

            // Bản sao đang giữ cho lượt này chuyển cho người kế tiếp trong hàng chờ, hoặc về "Sẵn sàng".
            var note = await ReservationQueue.ReleaseHoldAsync(_reservations, _books, reservation.BookTitleId, today, ct, Audit());
            await ReservationQueue.RenumberAsync(_reservations, reservation.BookTitleId, ct);

            await _logs.AddAsync(new SystemLog
            {
                AccountId = reservation.ReaderId,
                Action = $"Hết hạn giữ chỗ sách \"{reservation.BookTitle?.Title}\" (quá {Reservation.HoldDays} ngày chưa nhận){note}",
                RelatedObject = $"Reservation:{reservation.Id}",
                Timestamp = _clock.Now
            }, ct);
            await _notifications.AddAsync(NotificationFactory.Create(
                reservation.ReaderId, NotificationType.HetHanGiuCho,
                $"Lượt giữ chỗ sách \"{reservation.BookTitle?.Title}\" đã hết hạn vì quá {Reservation.HoldDays} ngày chưa nhận. Bạn có thể đặt trước lại.",
                NotificationFactory.ReservationsUrl, _clock.Now), ct);
        }

        await _uow.SaveChangesAsync(ct);
        return expired.Count;
    }

    /// <summary>Kiểm tra quy định đặt trước (FR-01-05); trả về đầu sách và lý do bị chặn (null = được phép).</summary>
    private async Task<(BookTitle Book, string? Reason)> EvaluateAsync(int readerId, int bookTitleId, CancellationToken ct)
    {
        var book = await _books.GetWithCopiesAsync(bookTitleId, ct)
                   ?? throw new NotFoundException("Không tìm thấy đầu sách (có thể đã bị gỡ khỏi kho).");

        var active = await _reservations.GetActiveByReaderAsync(readerId, ct);
        if (active.Any(r => r.BookTitleId == bookTitleId))
        {
            return (book, "Bạn đã đặt trước sách này rồi. Xem hoặc hủy trong mục \"Đặt trước\".");
        }

        var loans = await _loans.GetActiveByReaderAsync(readerId, ct);
        if (loans.Any(l => l.Copy.BookTitleId == bookTitleId))
        {
            return (book, "Bạn đang mượn một bản sao của sách này nên không thể đặt trước.");
        }

        // Chỉ đặt trước khi KHÔNG còn bản sao sẵn sàng nhưng vẫn có bản sao đang lưu hành (sẽ được trả về).
        if (book.Copies.Any(c => c.Status == CopyStatus.SanSang))
        {
            return (book, "Sách vẫn còn bản sao sẵn sàng — bạn có thể mượn trực tiếp tại quầy thủ thư, không cần đặt trước.");
        }

        if (!book.Copies.Any(c => c.Status is CopyStatus.DangDuocMuon or CopyStatus.DangGiuCho))
        {
            return (book, "Đầu sách hiện không có bản sao nào đang lưu hành nên không thể đặt trước.");
        }

        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        if (active.Count >= policy.MaxReservations)
        {
            return (book,
                $"Bạn đã đạt số lượt đặt trước tối đa ({policy.MaxReservations} lượt). " +
                "Hãy hủy bớt một lượt hoặc nhận sách đã sẵn sàng rồi đặt tiếp.");
        }

        return (book, null);
    }

    private QueueAudit Audit() => new(_logs, _notifications, _clock.Now);

    private static ReservationDto ToDto(Reservation r, string title) =>
        new(r.Id, r.BookTitleId, title, r.Status, r.QueuePosition, r.ReservedAt, r.HoldUntil);
}
