using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface IStaffTaskService
{
    /// <summary>Việc cần làm hôm nay của Thủ thư: quá hạn, giữ chỗ chờ nhận, phiếu phạt chưa thu.</summary>
    Task<StaffTasksDto> GetAsync(CancellationToken ct = default);
}
