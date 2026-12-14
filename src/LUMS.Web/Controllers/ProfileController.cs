
using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

/// <summary>
/// Trang hồ sơ cá nhân — dùng chung cho mọi vai trò.
/// Người dùng chỉ được xem và cập nhật tài khoản của chính mình.
/// </summary>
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

    // POST /Profile/UpdateProfile
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(
        UpdateProfileRequest request,
        CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                ?? "Thông tin cập nhật không hợp lệ.";

            return RedirectToAction(nameof(Index));
        }

        try
        {
            await _profiles.UpdateProfileAsync(
    User.GetAccountId(),
    request,
    ct);

await AuthCookie.RefreshFullNameAsync(
    HttpContext,
    request.FullName.Trim());

TempData["Flash"] = "Đã cập nhật thông tin cá nhân.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    // POST /Profile/ChangePassword
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken ct)
    {
        // Validate on the server before calling the service.
        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
        {
            TempData["Error"] = "Vui lòng nhập mật khẩu hiện tại.";
            return RedirectToAction(nameof(Index));
        }

        if (string.IsNullOrEmpty(request.NewPassword))
        {
            TempData["Error"] = "Vui lòng nhập mật khẩu mới.";
            return RedirectToAction(nameof(Index));
        }

        if (request.NewPassword.Length < 8)
        {
            TempData["Error"] = "Mật khẩu mới phải có ít nhất 8 ký tự.";
            return RedirectToAction(nameof(Index));
        }

        if (string.Equals(
                request.CurrentPassword,
                request.NewPassword,
                StringComparison.Ordinal))
        {
            TempData["Error"] = "Mật khẩu mới không được trùng mật khẩu hiện tại.";
            return RedirectToAction(nameof(Index));
        }

        if (string.IsNullOrEmpty(request.ConfirmNewPassword))
        {
            TempData["Error"] = "Vui lòng xác nhận mật khẩu mới.";
            return RedirectToAction(nameof(Index));
        }

        if (!string.Equals(
                request.NewPassword,
                request.ConfirmNewPassword,
                StringComparison.Ordinal))
        {
            TempData["Error"] = "Mật khẩu xác nhận không khớp.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                ?? "Thông tin đổi mật khẩu không hợp lệ.";

            return RedirectToAction(nameof(Index));
        }

        try
        {
            await _profiles.ChangePasswordAsync(
                User.GetAccountId(),
                request,
                ct);

            TempData["Flash"] = "Đã đổi mật khẩu thành công.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    // POST /Profile/Avatar — multipart, ô file tên "avatar".
    [HttpPost]
    [RequestSizeLimit(FormFileExtensions.UploadRequestLimit)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = FormFileExtensions.UploadRequestLimit)]
    public async Task<IActionResult> Avatar(
        IFormFile? avatar,
        CancellationToken ct)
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
                var url = await _profiles.UpdateAvatarAsync(
                    User.GetAccountId(),
                    upload,
                    ct);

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
