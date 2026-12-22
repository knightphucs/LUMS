using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Tests.Fakes;

public sealed class FakeReservationRepository : IReservationRepository
{
    public List<(int BookTitleId, int ReaderId)> Pending { get; } = new();

    /// <summary>Lượt đặt trước đầy đủ (dùng cho GetReadyForPickupAsync, hàng chờ, đặt trước/hủy).</summary>
    public List<Reservation> Items { get; } = new();

    public Task<IReadOnlyList<int>> GetBookIdsWithPendingReservationsAsync(
        IReadOnlyCollection<int> bookTitleIds, int excludeReaderId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<int>>(
            Pending.Where(p => p.ReaderId != excludeReaderId && bookTitleIds.Contains(p.BookTitleId))
                   .Select(p => p.BookTitleId)
                   .Distinct()
                   .ToList());

    public Task<IReadOnlyList<Reservation>> GetActiveByReaderAsync(int readerId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reservation>>(Items
            .Where(r => r.ReaderId == readerId && r.IsActive)
            .OrderBy(r => r.ReservedAt)
            .ToList());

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

    public Task<IReadOnlyList<Reservation>> GetPendingQueueAsync(int bookTitleId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reservation>>(Items
            .Where(r => r.BookTitleId == bookTitleId && r.Status == ReservationStatus.DangCho)
            .OrderBy(r => r.QueuePosition)
            .ThenBy(r => r.ReservedAt)
            .ToList());

    public Task<Reservation?> GetActiveForReaderAsync(int readerId, int bookTitleId, CancellationToken ct = default) =>
        Task.FromResult(Items
            .Where(r => r.ReaderId == readerId && r.BookTitleId == bookTitleId && r.IsActive)
            .OrderBy(r => r.ReservedAt)
            .FirstOrDefault());

    public Task<IReadOnlyList<Reservation>> GetExpiredHoldsAsync(DateOnly today, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reservation>>(Items
            .Where(r => r.Status == ReservationStatus.SanSangNhanSach && r.HoldUntil is { } until && until < today)
            .OrderBy(r => r.HoldUntil).ThenBy(r => r.Id)
            .ToList());

    public Task<IReadOnlyList<Reservation>> SearchAsync(
        string? readerCode, bool activeOnly, int take, CancellationToken ct = default)
    {
        var code = readerCode?.Trim();
        return Task.FromResult<IReadOnlyList<Reservation>>(Items
            .Where(r => string.IsNullOrEmpty(code) || r.Reader.Code == code || r.Reader.Email == code)
            .Where(r => !activeOnly || r.IsActive)
            .OrderByDescending(r => r.ReservedAt).ThenByDescending(r => r.Id)
            .Take(take)
            .ToList());
    }

    public Task<IReadOnlyList<Reservation>> GetActiveQueuesAsync(
        string? titleKeyword, string? readerCode, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Reservation>>(Items
            .Where(r => r.IsActive)
            .Where(r => string.IsNullOrEmpty(titleKeyword)
                        || r.BookTitle.Title.Contains(titleKeyword, StringComparison.OrdinalIgnoreCase))
            .Where(r => string.IsNullOrEmpty(readerCode) || r.Reader.Code == readerCode || r.Reader.Email == readerCode)
            .OrderBy(r => r.BookTitle.Title)
            .ThenBy(r => r.BookTitleId)
            .ThenByDescending(r => r.Status == ReservationStatus.SanSangNhanSach)
            .ThenBy(r => r.QueuePosition)
            .ThenBy(r => r.ReservedAt)
            .Take(take)
            .ToList());

    public Task<Reservation?> GetForUpdateAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(r => r.Id == id));

    public Task<Reservation?> GetByIdAsync(object id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(r => r.Id.Equals(id)));

    /// <summary>Tự cấp Id tăng dần như cột identity.</summary>
    public Task AddAsync(Reservation entity, CancellationToken ct = default)
    {
        if (entity.Id == 0)
        {
            entity.Id = Items.Count == 0 ? 1 : Items.Max(r => r.Id) + 1;
        }

        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(Reservation entity)
    {
    }

    public void Remove(Reservation entity) => Items.Remove(entity);
}
