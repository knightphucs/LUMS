using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LUMS.Infrastructure.Repositories;

public class NotificationRepository : EfRepository<Notification>, INotificationRepository
{
    public NotificationRepository(LumsDbContext db) : base(db)
    {
    }

    public async Task<PagedResult<Notification>> GetByAccountAsync(
        int accountId, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Db.Notifications.AsNoTracking().Where(n => n.AccountId == accountId);
        var total = await query.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var items = await query
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<Notification>(items, total, page, pageSize);
    }

    public Task<int> CountUnreadAsync(int accountId, CancellationToken ct = default) =>
        Db.Notifications.CountAsync(n => n.AccountId == accountId && n.ReadAt == null, ct);

    public async Task<IReadOnlyList<Notification>> GetUnreadForUpdateAsync(int accountId, CancellationToken ct = default) =>
        await Db.Notifications.Where(n => n.AccountId == accountId && n.ReadAt == null).ToListAsync(ct);

    public Task<Notification?> GetForUpdateAsync(int id, CancellationToken ct = default) =>
        Db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct);

    public Task<bool> ExistsAsync(int accountId, string dedupKey, CancellationToken ct = default) =>
        Db.Notifications.AnyAsync(n => n.AccountId == accountId && n.DedupKey == dedupKey, ct);
}
