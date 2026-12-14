using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Chức năng riêng của Quản trị viên.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/admin")]
[Tags("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public class AdminApiController : ControllerBase
{
    private readonly IDashboardService _dashboard;
    private readonly IPolicyService _policies;
    private readonly ISystemLogService _systemLog;

    public AdminApiController(IDashboardService dashboard, IPolicyService policies, ISystemLogService systemLog)
    {
        _dashboard = dashboard;
        _policies = policies;
        _systemLog = systemLog;
    }

    /// <summary>Số liệu tổng quan: sách đang mượn/quá hạn, tiền phạt tháng này, tài khoản, nhật ký hệ thống, quy định hiện hành.</summary>
    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard(CancellationToken ct) =>
        Ok(await _dashboard.GetAsync(ct));

    /// <summary>Nhật ký hệ thống (FR-03-04): lọc theo khoảng ngày và từ khóa (nội dung hoặc tên người thực hiện), mới nhất trước.</summary>
    /// <response code="409">Ngày bắt đầu sau ngày kết thúc.</response>
    [HttpGet("system-log")]
    public async Task<ActionResult<PagedResult<SystemLogDto>>> GetSystemLog(
        [FromQuery] SystemLogCriteria criteria, CancellationToken ct) =>
        Ok(await _systemLog.SearchAsync(criteria, ct));

    /// <summary>Quy định mượn trả hiện hành.</summary>
    [HttpGet("policy")]
    public async Task<ActionResult<PolicyDto>> GetPolicy(CancellationToken ct) =>
        Ok(await _policies.GetCurrentAsync(ct));

    /// <summary>Cập nhật quy định mượn trả; trả về quy định sau khi lưu.</summary>
    /// <response code="400">Giá trị không hợp lệ (lỗi theo từng trường).</response>
    [HttpPut("policy")]
    [ProducesResponseType<PolicyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PolicyDto>> UpdatePolicy(UpdatePolicyRequest request, CancellationToken ct)
    {
        await _policies.UpdateAsync(request, User.GetAccountId(), ct);
        return Ok(await _policies.GetCurrentAsync(ct));
    }
}
