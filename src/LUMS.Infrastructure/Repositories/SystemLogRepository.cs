using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LUMS.Infrastructure.Repositories;

public class SystemLogRepository : EfRepository<SystemLog>, ISystemLogRepository
{
    public SystemLogRepository(LumsDbContext db) : base(db)
    {
    }

    public async Task<IReadOnlyList<SystemLog>> GetRecentAsync(int take, CancellationToken ct = default) =>
        await Db.SystemLogs.AsNoTracking()
            .Include(l => l.Account)
            .OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id)
            .Take(take)
            .ToListAsync(ct);

    public async Task<PagedResult<SystemLog>> SearchAsync(
        DateTime? from, DateTime? toExclusive, string? keyword, int page, int pageSize,
        int? accountId = null, CancellationToken ct = default)
    {
        var query = Db.SystemLogs.AsNoTracking().AsQueryable();

        if (accountId is { } owner)
            query = query.Where(l => l.AccountId == owner);
        if (from is { } start)
            query = query.Where(l => l.Timestamp >= start);
        if (toExclusive is { } end)
            query = query.Where(l => l.Timestamp < end);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var text = keyword.Trim();
            query = query.Where(l => l.Action.Contains(text) || l.Account.FullName.Contains(text));
        }

        var total = await query.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var items = await query
            .Include(l => l.Account)
            .OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<SystemLog>(items, total, page, pageSize);
    }
}
