using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

/// <summary>
/// Trang hồ sơ cá nhân, dùng chung cho mọi vai trò.
/// Người dùng chỉ được xem và cập nhật tài khoản của chính mình.
/// </summary>
[Authorize]
public class ProfileController : Controller
{
    private readonly IProfileService _profiles;

    /// <summary>
    /// Khởi tạo controller hồ sơ cá nhân.
    /// </summary>
    public ProfileController(IProfileService profiles)
    {
        _profiles = profiles;
    }

    /// <summary>
    /// Hiển thị thông tin hồ sơ của tài khoản đang đăng nhập.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await _profiles.GetAsync(User.GetAccountId(), ct));

    /// <summary>
    /// Cập nhật thông tin cá nhân.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(
        UpdateProfileViewModel request,
        CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage)
                .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
                ?? "Thông tin cập nhật không hợp lệ.";

            return RedirectToAction(nameof(Index));
        }

        try
        {
            var dto = new UpdateProfileRequest(
                request.FullName,
                request.Email,
                request.PhoneNumber);

            await _profiles.UpdateProfileAsync(
                User.GetAccountId(),
                dto,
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

    /// <summary>
    /// Thay đổi mật khẩu của tài khoản đang đăng nhập.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordViewModel request,
        CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage)
                .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
                ?? "Thông tin đổi mật khẩu không hợp lệ.";

            return RedirectToAction(nameof(Index));
        }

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

        try
        {
            var dto = new ChangePasswordRequest(
                request.CurrentPassword,
                request.NewPassword,
                request.ConfirmNewPassword);

            await _profiles.ChangePasswordAsync(
                User.GetAccountId(),
                dto,
                ct);

            TempData["Flash"] = "Đã đổi mật khẩu thành công.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Tải lên và cập nhật ảnh đại diện.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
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

    /// <summary>
    /// Gỡ ảnh đại diện của tài khoản đang đăng nhập.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAvatar(CancellationToken ct)
    {
        await _profiles.RemoveAvatarAsync(User.GetAccountId(), ct);

        await AuthCookie.RefreshAvatarAsync(HttpContext, null);

        TempData["Flash"] = "Đã gỡ ảnh đại diện.";

        return RedirectToAction(nameof(Index));
    }
}
