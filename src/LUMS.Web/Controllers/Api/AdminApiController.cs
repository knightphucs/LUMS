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

    public AdminApiController(IDashboardService dashboard, IPolicyService policies)
    {
        _dashboard = dashboard;
        _policies = policies;
    }

    /// <summary>Số liệu tổng quan: sách đang mượn/quá hạn, tiền phạt tháng này, tài khoản, nhật ký hệ thống, quy định hiện hành.</summary>
    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard(CancellationToken ct) =>
        Ok(await _dashboard.GetAsync(ct));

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
