using LUMS.Core.Dtos;
using LUMS.Core.Entities;

namespace LUMS.Core.Interfaces.Repositories;

public interface ISystemLogRepository : IRepository<SystemLog>
{
    Task<IReadOnlyList<SystemLog>> GetRecentAsync(int take, CancellationToken ct = default);

    /// <summary>
    /// Tìm nhật ký (FR-03-04), mới nhất trước, kèm Account; không tracking. <paramref name="from"/> tính từ đầu ngày,
    /// <paramref name="toExclusive"/> là mốc loại trừ (đầu ngày kế tiếp). keyword khớp nội dung hành động hoặc họ tên.
    /// <paramref name="accountId"/> khác null thì chỉ lấy nhật ký của tài khoản đó.
    /// </summary>
    Task<PagedResult<SystemLog>> SearchAsync(
        DateTime? from, DateTime? toExclusive, string? keyword, int page, int pageSize,
        int? accountId = null, CancellationToken ct = default);
}
