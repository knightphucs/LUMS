using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Tests.Fakes;

public sealed class FakeSystemLogRepository : ISystemLogRepository
{
    public List<SystemLog> Items { get; } = new();

    public Task<IReadOnlyList<SystemLog>> GetRecentAsync(int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SystemLog>>(Items.OrderByDescending(l => l.Timestamp).Take(take).ToList());

    public Task<PagedResult<SystemLog>> SearchAsync(
        DateTime? from, DateTime? toExclusive, string? keyword, int page, int pageSize,
        int? accountId = null, CancellationToken ct = default)
    {
        var matches = Items
            .Where(l => accountId is null || l.AccountId == accountId)
            .Where(l => from is null || l.Timestamp >= from)
            .Where(l => toExclusive is null || l.Timestamp < toExclusive)
            .Where(l => string.IsNullOrWhiteSpace(keyword)
                        || l.Action.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                        || l.Account.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id)
            .ToList();
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(matches.Count / (double)pageSize)));
        return Task.FromResult(new PagedResult<SystemLog>(
            matches.Skip((page - 1) * pageSize).Take(pageSize).ToList(), matches.Count, page, pageSize));
    }

    public Task<SystemLog?> GetByIdAsync(object id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(l => l.Id.Equals(id)));

    public Task AddAsync(SystemLog entity, CancellationToken ct = default)
    {
        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(SystemLog entity)
    {
    }

    public void Remove(SystemLog entity) => Items.Remove(entity);
}
