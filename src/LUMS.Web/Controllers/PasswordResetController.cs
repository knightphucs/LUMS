using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

/// <summary>
/// FR-00-03 Quên / đặt lại mật khẩu (Wireframe 00d). Chưa có dịch vụ email nên bản demo hiển thị liên kết đặt lại
/// ngay trên màn hình khi <c>PasswordReset:ShowDemoLink</c> = true (chỉ bật ở Development).
/// </summary>
public class PasswordResetController : Controller
{
    /// <summary>Phản hồi chung: giống hệt nhau dù Email/MSSV có tồn tại hay không (không lộ thông tin tài khoản).</summary>
    public const string GenericMessage =
        "Nếu tài khoản tồn tại, hướng dẫn đặt lại mật khẩu đã được gửi tới Email của tài khoản đó.";

    private readonly IPasswordResetService _reset;
    private readonly IConfiguration _config;
    private readonly ILogger<PasswordResetController> _logger;

    public PasswordResetController(
        IPasswordResetService reset, IConfiguration config, ILogger<PasswordResetController> logger)
    {
        _reset = reset;
        _config = config;
        _logger = logger;
    }

    // GET /Account/ForgotPassword
    [HttpGet("Account/ForgotPassword")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    // POST /Account/ForgotPassword
    [HttpPost("Account/ForgotPassword")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var token = await _reset.RequestResetAsync(model.Identifier, ct);

        if (_config.GetValue<bool>("PasswordReset:ShowDemoLink"))
        {
            var link = Url.Action(nameof(ResetPassword), "PasswordReset", new { token }, Request.Scheme);
            ViewData["DemoLink"] = link;
            _logger.LogInformation("Liên kết đặt lại mật khẩu (demo, không có email): {Link}", link);
        }

        ViewData["Sent"] = true;
        return View(model);
    }

    // GET /Account/ResetPassword?token=
    [HttpGet("Account/ResetPassword")]
    public async Task<IActionResult> ResetPassword(string? token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token) || !await _reset.IsTokenValidAsync(token, ct))
        {
            ViewData["Invalid"] = true;
            return View(new ResetPasswordViewModel());
        }

        return View(new ResetPasswordViewModel { Token = token });
    }

    // POST /Account/ResetPassword
    [HttpPost("Account/ResetPassword")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            await _reset.ResetPasswordAsync(model.Token, model.NewPassword, model.ConfirmPassword, ct);
        }
        catch (DomainException ex)
        {
            if (ex.Message == Core.Services.PasswordResetService.InvalidLinkMessage)
            {
                ViewData["Invalid"] = true;
            }
            else
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            return View(model);
        }

        ViewData["Done"] = true;
        return View(new ResetPasswordViewModel());
    }
}
