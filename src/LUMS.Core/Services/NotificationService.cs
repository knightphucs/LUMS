using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;

    public NotificationService(INotificationRepository notifications, IUnitOfWork uow, IClock clock)
    {
        _notifications = notifications;
        _uow = uow;
        _clock = clock;
    }

    public async Task<PagedResult<NotificationDto>> GetMineAsync(
        int accountId, int page, int pageSize, CancellationToken ct = default)
    {
        var result = await _notifications.GetByAccountAsync(
            accountId, Math.Max(1, page), Math.Clamp(pageSize, 1, 50), ct);
        var items = result.Items
            .Select(n => new NotificationDto(n.Id, n.Type, n.Message, n.Url, n.CreatedAt, n.IsRead))
            .ToList();
        return new PagedResult<NotificationDto>(items, result.TotalCount, result.Page, result.PageSize);
    }

    public Task<int> CountUnreadAsync(int accountId, CancellationToken ct = default) =>
        _notifications.CountUnreadAsync(accountId, ct);

    public async Task<string?> OpenAsync(int notificationId, int accountId, CancellationToken ct = default)
    {
        var notification = await _notifications.GetForUpdateAsync(notificationId, ct)
                           ?? throw new NotFoundException("Không tìm thấy thông báo.");
        if (notification.AccountId != accountId)
        {
            throw new ForbiddenException("Đây không phải thông báo của bạn.");
        }

        if (notification.ReadAt is null)
        {
            notification.ReadAt = _clock.Now;
            await _uow.SaveChangesAsync(ct);
        }

        return notification.Url;
    }

    public async Task<int> MarkAllReadAsync(int accountId, CancellationToken ct = default)
    {
        var unread = await _notifications.GetUnreadForUpdateAsync(accountId, ct);
        if (unread.Count == 0)
        {
            return 0;
        }

        var now = _clock.Now;
        foreach (var n in unread)
        {
            n.ReadAt = now;
        }

        await _uow.SaveChangesAsync(ct);
        return unread.Count;
    }
}
