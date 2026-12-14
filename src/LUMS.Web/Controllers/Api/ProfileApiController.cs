using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>
/// API quản lý hồ sơ cá nhân của tài khoản đang đăng nhập.
/// </summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/profile")]
[Tags("Profile")]
[Authorize]
public class ProfileApiController : ControllerBase
{
    private readonly IProfileService _profiles;

    public ProfileApiController(IProfileService profiles)
    {
        _profiles = profiles;
    }

    /// <summary>
    /// Cập nhật thông tin hồ sơ cá nhân.
    /// </summary>
    [HttpPut]
    public async Task<ActionResult<ProfileDto>> UpdateProfile(
        [FromBody] UpdateProfileViewModel request,
        CancellationToken ct)
    {
        var dto = new UpdateProfileRequest(
            request.FullName,
            request.Email,
            request.PhoneNumber);

        var accountId = User.GetAccountId();

        await _profiles.UpdateProfileAsync(accountId, dto, ct);

        await AuthCookie.RefreshFullNameAsync(
            HttpContext,
            request.FullName.Trim());

        var profile = await _profiles.GetAsync(accountId, ct);

        return Ok(profile);
    }

    /// <summary>
    /// Thay đổi mật khẩu của tài khoản đang đăng nhập.
    /// </summary>
    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordViewModel request,
        CancellationToken ct)
    {
        var dto = new ChangePasswordRequest(
            request.CurrentPassword,
            request.NewPassword,
            request.ConfirmNewPassword);

        await _profiles.ChangePasswordAsync(
            User.GetAccountId(),
            dto,
            ct);

        return NoContent();
    }
}
