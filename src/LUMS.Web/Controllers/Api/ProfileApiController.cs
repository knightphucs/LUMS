using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>
/// API quản lý hồ sơ cá nhân của tài khoản đang đăng nhập.
/// Người dùng có thể xem, cập nhật thông tin, đổi mật khẩu và quản lý ảnh đại diện.
/// </summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/profile")]
[Tags("Profile")]
[Authorize]
public class ProfileApiController : ControllerBase
{
    private readonly IProfileService _profiles;

    /// <summary>
    /// Khởi tạo API hồ sơ cá nhân.
    /// </summary>
    public ProfileApiController(IProfileService profiles)
    {
        _profiles = profiles;
    }

    /// <summary>
    /// Lấy thông tin hồ sơ của tài khoản đang đăng nhập.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ProfileDto>> Get(
        CancellationToken ct) =>
        Ok(await _profiles.GetAsync(User.GetAccountId(), ct));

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

        await _profiles.UpdateProfileAsync(
            accountId,
            dto,
            ct);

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

    /// <summary>
    /// Cập nhật ảnh đại diện.
    /// Ảnh được gửi bằng multipart/form-data với tên trường là avatar.
    /// </summary>
    /// <response code="409">
    /// Ảnh sai định dạng hoặc vượt quá dung lượng cho phép.
    /// </response>
    [HttpPut("avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(FormFileExtensions.UploadRequestLimit)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = FormFileExtensions.UploadRequestLimit)]
    public async Task<ActionResult<AvatarResult>> UpdateAvatar(
        IFormFile? avatar,
        CancellationToken ct)
    {
        var upload = avatar.ToUpload();

        if (upload is null)
        {
            return Problem(
                detail: "Vui lòng chọn một tệp ảnh.",
                statusCode: StatusCodes.Status400BadRequest,
                title: "Thiếu tệp ảnh");
        }

        await using (upload.Content)
        {
            var url = await _profiles.UpdateAvatarAsync(
                User.GetAccountId(),
                upload,
                ct);

            await AuthCookie.RefreshAvatarAsync(HttpContext, url);

            return Ok(new AvatarResult(url));
        }
    }

    /// <summary>
    /// Gỡ ảnh đại diện của tài khoản đang đăng nhập.
    /// </summary>
    [HttpDelete("avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAvatar(
        CancellationToken ct)
    {
        await _profiles.RemoveAvatarAsync(
            User.GetAccountId(),
            ct);

        await AuthCookie.RefreshAvatarAsync(HttpContext, null);

        return NoContent();
    }
}