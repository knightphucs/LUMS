using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Quản lý tài khoản và duyệt đăng ký mới (FR-03-01).</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/admin/accounts")]
[Tags("Admin - Accounts")]
[Authorize(Roles = AppRoles.Admin)]
public sealed class AdminAccountsApiController(IAccountService accounts) : ControllerBase
{
    /// <summary>Danh sách tài khoản, có thể lọc theo vai trò và trạng thái.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ManagedAccountDto>>> Search(
        [FromQuery] AccountSearchCriteria criteria, CancellationToken ct) =>
        Ok(await accounts.SearchAsync(criteria, ct));

    /// <summary>Chi tiết tài khoản để điền biểu mẫu sửa.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ManagedAccountDto>> Get(int id, CancellationToken ct) =>
        Ok(await accounts.GetAsync(id, ct));

    /// <summary>Tạo tài khoản với mật khẩu ban đầu do Admin cung cấp.</summary>
    [HttpPost]
    [ProducesResponseType<ManagedAccountDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ManagedAccountDto>> Create(CreateAccountRequest request, CancellationToken ct)
    {
        var account = await accounts.CreateAsync(request, User.GetAccountId(), ct);
        return CreatedAtAction(nameof(Get), new { id = account.Id }, account);
    }

    /// <summary>Sửa thông tin, vai trò và trạng thái tài khoản.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ManagedAccountDto>> Update(int id, UpdateAccountRequest request, CancellationToken ct) =>
        Ok(await accounts.UpdateAsync(id, request, User.GetAccountId(), ct));

    /// <summary>Khóa tài khoản. Admin không thể tự khóa mình.</summary>
    [HttpPost("{id:int}/lock")]
    public async Task<ActionResult<ManagedAccountDto>> Lock(int id, CancellationToken ct) =>
        Ok(await accounts.LockAsync(id, User.GetAccountId(), ct));

    /// <summary>Mở lại tài khoản đã khóa.</summary>
    [HttpPost("{id:int}/unlock")]
    public async Task<ActionResult<ManagedAccountDto>> Unlock(int id, CancellationToken ct) =>
        Ok(await accounts.UnlockAsync(id, User.GetAccountId(), ct));

    /// <summary>Chuyển tài khoản chờ xác nhận sang hoạt động.</summary>
    [HttpPost("{id:int}/approve")]
    public async Task<ActionResult<ManagedAccountDto>> Approve(int id, CancellationToken ct) =>
        Ok(await accounts.ApproveAsync(id, User.GetAccountId(), ct));
}
