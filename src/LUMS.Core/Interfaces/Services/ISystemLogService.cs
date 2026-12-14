using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

/// <summary>Xem nhật ký hệ thống đầy đủ cho Admin (FR-03-04); Dashboard chỉ hiện vài dòng mới nhất.</summary>
public interface ISystemLogService
{
    /// <summary>
    /// Nhật ký mới nhất trước, có phân trang, lọc theo khoảng ngày và từ khóa. Ngày bắt đầu sau ngày kết thúc
    /// → <c>DomainException</c>.
    /// </summary>
    Task<PagedResult<SystemLogDto>> SearchAsync(SystemLogCriteria criteria, CancellationToken ct = default);
}
