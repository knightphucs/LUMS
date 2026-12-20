using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Core.Services;

/// <summary>
/// Thao tác chung trên hàng chờ đặt trước (FR-01-05), dùng cho cả ReservationService (đặt/hủy) và LoanService
/// (trả sách, mượn sách). Không gọi SaveChanges — người gọi lưu một lần cùng thay đổi của mình.
/// </summary>
public static class ReservationQueue
{
    /// <summary>
    /// Hàng chờ "Đang chờ" của đầu sách. Lọc lại trạng thái trong bộ nhớ: entity đang track có thể đã đổi trạng thái
    /// (hủy, chuyển "Sẵn sàng nhận sách", hoàn tất) trong giao dịch hiện tại mà DB chưa biết.
    /// </summary>
    public static async Task<List<Reservation>> LoadPendingAsync(
        IReservationRepository reservations, int bookTitleId, CancellationToken ct)
    {
        var queue = await reservations.GetPendingQueueAsync(bookTitleId, ct);
        return queue.Where(r => r.Status == ReservationStatus.DangCho).ToList();
    }

    /// <summary>Đánh lại hạng 1..n cho hàng chờ (đã sắp theo hạng cũ rồi thời điểm đặt).</summary>
    public static void Renumber(IReadOnlyList<Reservation> queue)
    {
        for (var i = 0; i < queue.Count; i++)
        {
            queue[i].QueuePosition = i + 1;
        }
    }

    /// <summary>Tải lại hàng chờ của đầu sách rồi đánh lại hạng.</summary>
    public static async Task RenumberAsync(IReservationRepository reservations, int bookTitleId, CancellationToken ct) =>
        Renumber(await LoadPendingAsync(reservations, bookTitleId, ct));

    /// <summary>
    /// Có một bản sao vừa được dành cho hàng chờ: người đứng đầu chuyển "Sẵn sàng nhận sách" (giữ HoldDays ngày)
    /// và các lượt còn lại được đánh lại hạng. Trả về lượt được chuyển, hoặc null nếu hàng chờ trống.
    /// </summary>
    public static async Task<Reservation?> PromoteNextAsync(
        IReservationRepository reservations, int bookTitleId, DateOnly today, CancellationToken ct,
        QueueAudit? audit = null)
    {
        var queue = await LoadPendingAsync(reservations, bookTitleId, ct);

        // Độc giả bị khóa / chưa xác nhận không thể nhận sách: lượt của họ bị hủy khi đến lượt, hàng chờ chuyển cho người kế tiếp.
        Reservation? next = null;
        var remaining = new List<Reservation>();
        foreach (var reservation in queue)
        {
            if (!CanReceiveHold(reservation))
            {
                reservation.Status = ReservationStatus.DaHuy;
                reservation.HoldUntil = null;
                if (audit is not null)
                {
                    await audit.Logs.AddAsync(new SystemLog
                    {
                        AccountId = reservation.ReaderId,
                        Action = $"Hủy lượt đặt trước sách \"{reservation.BookTitle?.Title}\" khi đến lượt: tài khoản Độc giả không còn hoạt động",
                        RelatedObject = $"Reservation:{reservation.Id}",
                        Timestamp = audit.Now
                    }, ct);
                }
            }
            else if (next is null)
            {
                next = reservation;
            }
            else
            {
                remaining.Add(reservation);
            }
        }

        if (next is null)
        {
            return null;
        }

        next.Status = ReservationStatus.SanSangNhanSach;
        next.HoldUntil = today.AddDays(Reservation.HoldDays);
        next.QueuePosition = 1;
        if (audit is not null)
        {
            await audit.Notifications.AddAsync(NotificationFactory.Create(
                next.ReaderId, NotificationType.SachSanSang,
                $"Sách \"{next.BookTitle?.Title}\" đã sẵn sàng cho bạn. Vui lòng đến quầy nhận trước ngày {next.HoldUntil:dd/MM/yyyy}.",
                NotificationFactory.ReservationsUrl, audit.Now), ct);
        }
        Renumber(remaining);
        return next;
    }

    /// <summary>Chỉ Độc giả đang hoạt động mới được giữ chỗ (Reader chưa nạp thì coi là hợp lệ).</summary>
    private static bool CanReceiveHold(Reservation reservation) =>
        reservation.Reader is null || reservation.Reader.Status == AccountStatus.HoatDong;

    /// <summary>
    /// Một bản sao "Đang giữ chỗ" không còn dành cho lượt cũ (lượt bị hủy hoặc Độc giả đã mượn bản sao khác):
    /// chuyển giữ chỗ cho người kế tiếp trong hàng chờ, hoặc trả một bản sao đang giữ về "Sẵn sàng" nếu không còn ai chờ.
    /// Trả về ghi chú cho SystemLog.
    /// </summary>
    public static async Task<string> ReleaseHoldAsync(
        IReservationRepository reservations, IBookRepository books, int bookTitleId, DateOnly today, CancellationToken ct,
        QueueAudit? audit = null)
    {
        if (await PromoteNextAsync(reservations, bookTitleId, today, ct, audit) is not null)
        {
            return "; chuyển bản sao đang giữ cho lượt kế tiếp trong hàng chờ";
        }

        var book = await books.GetWithCopiesForUpdateAsync(bookTitleId, ct);
        var held = book?.Copies.OrderBy(c => c.Id).FirstOrDefault(c => c.Status == CopyStatus.DangGiuCho);
        if (held is null)
        {
            return string.Empty;
        }

        held.Status = CopyStatus.SanSang;
        return $"; bản sao {held.Id} trở lại Sẵn sàng";
    }
}
