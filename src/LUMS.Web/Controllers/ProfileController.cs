using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

/// <summary>Trang "Hồ sơ của tôi" — mọi vai trò tự xem thông tin và đổi/gỡ ảnh đại diện của chính mình.</summary>
[Authorize]
public class ProfileController : Controller
{
    private readonly IProfileService _profiles;

    public ProfileController(IProfileService profiles)
    {
        _profiles = profiles;
    }

    // GET /Profile
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await _profiles.GetAsync(User.GetAccountId(), ct));

    // POST /Profile/Avatar — multipart, ô file tên "avatar".
    [HttpPost]
    [RequestSizeLimit(FormFileExtensions.UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = FormFileExtensions.UploadRequestLimit)]
    public async Task<IActionResult> Avatar(IFormFile? avatar, CancellationToken ct)
    {
        var upload = avatar.ToUpload();
        if (upload is null)
        {
            TempData["Error"] = "Vui lòng chọn một tệp ảnh.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await using (upload.Content)
            {
                var url = await _profiles.UpdateAvatarAsync(User.GetAccountId(), upload, ct);
                await AuthCookie.RefreshAvatarAsync(HttpContext, url);
            }

            TempData["Flash"] = "Đã cập nhật ảnh đại diện.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    // POST /Profile/RemoveAvatar
    [HttpPost]
    public async Task<IActionResult> RemoveAvatar(CancellationToken ct)
    {
        await _profiles.RemoveAvatarAsync(User.GetAccountId(), ct);
        await AuthCookie.RefreshAvatarAsync(HttpContext, null);
        TempData["Flash"] = "Đã gỡ ảnh đại diện.";
        return RedirectToAction(nameof(Index));
    }
}
