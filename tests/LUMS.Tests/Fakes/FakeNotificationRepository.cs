using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Tests.Fakes;

public sealed class FakeNotificationRepository : INotificationRepository
{
    public List<Notification> Items { get; } = new();

    public Task<Notification?> GetByIdAsync(object id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(n => n.Id.Equals(id)));

    /// <summary>Tự cấp Id tăng dần như cột identity.</summary>
    public Task AddAsync(Notification entity, CancellationToken ct = default)
    {
        if (entity.Id == 0)
        {
            entity.Id = Items.Count == 0 ? 1 : Items.Max(n => n.Id) + 1;
        }

        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(Notification entity)
    {
    }

    public void Remove(Notification entity) => Items.Remove(entity);

    public Task<PagedResult<Notification>> GetByAccountAsync(
        int accountId, int page, int pageSize, CancellationToken ct = default)
    {
        var all = Items.Where(n => n.AccountId == accountId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).ToList();
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(all.Count / (double)pageSize)));
        return Task.FromResult(new PagedResult<Notification>(
            all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), all.Count, page, pageSize));
    }

    public Task<int> CountUnreadAsync(int accountId, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(n => n.AccountId == accountId && n.ReadAt is null));

    public Task<IReadOnlyList<Notification>> GetUnreadForUpdateAsync(int accountId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Notification>>(
            Items.Where(n => n.AccountId == accountId && n.ReadAt is null).ToList());

    public Task<Notification?> GetForUpdateAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(n => n.Id == id));

    public Task<bool> ExistsAsync(int accountId, string dedupKey, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(n => n.AccountId == accountId && n.DedupKey == dedupKey));
}
