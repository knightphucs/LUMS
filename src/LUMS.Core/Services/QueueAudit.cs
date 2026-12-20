using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Core.Services;

/// <summary>Nơi ghi nhật ký và thông báo khi thao tác trên hàng chờ đặt trước làm thay đổi lượt của Độc giả.</summary>
public sealed record QueueAudit(ISystemLogRepository Logs, INotificationRepository Notifications, DateTime Now);
