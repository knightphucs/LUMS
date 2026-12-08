using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Tests.Fakes;

public sealed class FakeReservationRepository : IReservationRepository
{
    public List<(int BookTitleId, int ReaderId)> Pending { get; } = new();

    /// <summary>Lượt đặt trước đầy đủ (dùng cho GetReadyForPickupAsync).</summary>
    public List<Reservation> Items { get; } = new();

    public Task<IReadOnlyList<int>> GetBookIdsWithPendingReservationsAsync(
        IReadOnlyCollection<int> bookTitleIds, int excludeReaderId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<int>>(
            Pending.Where(p => p.ReaderId != excludeReaderId && bookTitleIds.Contains(p.BookTitleId))
                   .Select(p => p.BookTitleId)
                   .Distinct()
                   .ToList());

    public Task<IReadOnlyList<Reservation>> GetActiveByReaderAsync(int readerId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reservation>>(Array.Empty<Reservation>());

    public Task<Reservation?> GetReadyForPickupAsync(int readerId, int bookTitleId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(r =>
            r.ReaderId == readerId && r.BookTitleId == bookTitleId && r.Status == ReservationStatus.SanSangNhanSach));
    public Task<Reservation?> GetNextPendingAsync(
    int bookTitleId,
    CancellationToken ct = default) =>
    Task.FromResult(Items
        .Where(r => r.BookTitleId == bookTitleId
                    && r.Status == ReservationStatus.DangCho)
        .OrderBy(r => r.QueuePosition)
        .ThenBy(r => r.ReservedAt)
        .FirstOrDefault());

    public Task<Reservation?> GetByIdAsync(object id, CancellationToken ct = default) => Task.FromResult<Reservation?>(null);

    public Task AddAsync(Reservation entity, CancellationToken ct = default) => Task.CompletedTask;

    public void Update(Reservation entity)
    {
    }

    public void Remove(Reservation entity)
    {
    }
}
