using LUMS.Core.Dtos;
using LUMS.Core.Entities;

namespace LUMS.Core.Interfaces.Repositories;

public interface INotificationRepository : IRepository<Notification>
{
    /// <summary>Thông báo của một tài khoản, mới nhất trước; không tracking. Trang vượt quá thì lấy trang cuối.</summary>
    Task<PagedResult<Notification>> GetByAccountAsync(int accountId, int page, int pageSize, CancellationToken ct = default);

    Task<int> CountUnreadAsync(int accountId, CancellationToken ct = default);

    /// <summary>Thông báo chưa đọc của tài khoản, CÓ tracking (để đánh dấu đã đọc).</summary>
    Task<IReadOnlyList<Notification>> GetUnreadForUpdateAsync(int accountId, CancellationToken ct = default);

    /// <summary>Thông báo theo Id, CÓ tracking.</summary>
    Task<Notification?> GetForUpdateAsync(int id, CancellationToken ct = default);

    /// <summary>Đã có thông báo nhắc với khóa này cho tài khoản chưa.</summary>
    Task<bool> ExistsAsync(int accountId, string dedupKey, CancellationToken ct = default);
}
