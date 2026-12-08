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
}
