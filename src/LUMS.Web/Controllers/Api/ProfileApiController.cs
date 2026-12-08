using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>"Hồ sơ của tôi" — mọi vai trò tự xem thông tin và đổi/gỡ ảnh đại diện của chính mình.</summary>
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

    /// <summary>Thông tin tài khoản của người đang đăng nhập.</summary>
    [HttpGet]
    public async Task<ActionResult<ProfileDto>> Get(CancellationToken ct) =>
        Ok(await _profiles.GetAsync(User.GetAccountId(), ct));

    /// <summary>Đổi ảnh đại diện (multipart, ô file tên <c>avatar</c>; ảnh tối đa 2 MB).</summary>
    /// <response code="409">Ảnh sai định dạng hoặc quá lớn.</response>
    [HttpPut("avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(FormFileExtensions.UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = FormFileExtensions.UploadRequestLimit)]
    public async Task<ActionResult<AvatarResult>> UpdateAvatar(IFormFile? avatar, CancellationToken ct)
    {
        var upload = avatar.ToUpload();
        if (upload is null)
        {
            return Problem(detail: "Vui lòng chọn một tệp ảnh.", statusCode: StatusCodes.Status400BadRequest, title: "Thiếu tệp ảnh");
        }

        await using (upload.Content)
        {
            var url = await _profiles.UpdateAvatarAsync(User.GetAccountId(), upload, ct);
            await AuthCookie.RefreshAvatarAsync(HttpContext, url);
            return Ok(new AvatarResult(url));
        }
    }

    /// <summary>Gỡ ảnh đại diện.</summary>
    [HttpDelete("avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveAvatar(CancellationToken ct)
    {
        await _profiles.RemoveAvatarAsync(User.GetAccountId(), ct);
        await AuthCookie.RefreshAvatarAsync(HttpContext, null);
        return NoContent();
    }
}
