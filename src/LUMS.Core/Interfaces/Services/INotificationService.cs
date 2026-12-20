using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface INotificationService
{
    Task<PagedResult<NotificationDto>> GetMineAsync(int accountId, int page, int pageSize, CancellationToken ct = default);

    Task<int> CountUnreadAsync(int accountId, CancellationToken ct = default);

    /// <summary>Đánh dấu đã đọc và trả về đường dẫn đích (nếu có). Không phải thông báo của mình → Forbidden.</summary>
    Task<string?> OpenAsync(int notificationId, int accountId, CancellationToken ct = default);

    Task<int> MarkAllReadAsync(int accountId, CancellationToken ct = default);
}
