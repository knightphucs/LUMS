using LUMS.Core.Entities;

namespace LUMS.Core.Interfaces.Repositories;

public interface IReservationRepository : IRepository<Reservation>
{
    Task<IReadOnlyList<int>> GetBookIdsWithPendingReservationsAsync(
        IReadOnlyCollection<int> bookTitleIds, int excludeReaderId, CancellationToken ct = default);

    Task<IReadOnlyList<Reservation>> GetActiveByReaderAsync(int readerId, CancellationToken ct = default);

    /// <summary>
    /// Lượt đặt trước "Sẵn sàng nhận sách" của Độc giả cho một đầu sách, CÓ tracking (để chuyển "Đã hoàn tất" khi
    /// mượn bản sao đang giữ chỗ — FR-02-01). Null nếu không có.
    /// </summary>
    Task<Reservation?> GetReadyForPickupAsync(int readerId, int bookTitleId, CancellationToken ct = default);
    Task<Reservation?> GetNextPendingAsync(
    int bookTitleId,
    CancellationToken ct = default);

    /// <summary>
    /// Hàng chờ "Đang chờ" của một đầu sách, sắp theo hạng rồi thời điểm đặt, CÓ tracking (để đánh lại hạng khi
    /// thêm/hủy lượt đặt trước — FR-01-05).
    /// </summary>
    Task<IReadOnlyList<Reservation>> GetPendingQueueAsync(int bookTitleId, CancellationToken ct = default);

    /// <summary>
    /// Lượt đặt trước còn hiệu lực (Đang chờ / Sẵn sàng nhận sách) của Độc giả cho một đầu sách, CÓ tracking — để hoàn tất
    /// khi Độc giả mượn một bản sao "Sẵn sàng" của chính đầu sách đó (FR-02-01). Null nếu không có.
    /// </summary>
    Task<Reservation?> GetActiveForReaderAsync(int readerId, int bookTitleId, CancellationToken ct = default);

    /// <summary>Lượt đặt trước theo Id kèm đầu sách, CÓ tracking (để hủy — FR-01-05). Null nếu không có.</summary>
    Task<Reservation?> GetForUpdateAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Lượt "Sẵn sàng nhận sách" đã quá hạn giữ chỗ (HoldUntil &lt; <paramref name="today"/>), kèm đầu sách, CÓ tracking
    /// để chuyển "Đã hủy" và nhả bản sao đang giữ (FR-01-05).
    /// </summary>
    Task<IReadOnlyList<Reservation>> GetExpiredHoldsAsync(DateOnly today, CancellationToken ct = default);
}
