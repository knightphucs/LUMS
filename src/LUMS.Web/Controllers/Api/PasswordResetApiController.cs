using LUMS.Core.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Quên / đặt lại mật khẩu (FR-00-03) — không cần đăng nhập.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/auth")]
[Tags("Auth")]
public class PasswordResetApiController : ControllerBase
{
    private readonly IPasswordResetService _reset;
    private readonly IConfiguration _config;

    public PasswordResetApiController(IPasswordResetService reset, IConfiguration config)
    {
        _reset = reset;
        _config = config;
    }

    /// <summary>Yêu cầu liên kết đặt lại mật khẩu. Phản hồi luôn giống nhau dù Email/MSSV có tồn tại hay không.</summary>
    /// <response code="202">Đã tiếp nhận.</response>
    [HttpPost("forgot-password")]
    [ProducesResponseType<ForgotPasswordResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        var token = await _reset.RequestResetAsync(request.Identifier, ct);
        string? link = _config.GetValue<bool>("PasswordReset:ShowDemoLink")
            ? Url.Action("ResetPassword", "PasswordReset", new { token }, Request.Scheme)
            : null;
        return Accepted(new ForgotPasswordResponse(PasswordResetController.GenericMessage, link));
    }

    /// <summary>Đặt mật khẩu mới bằng token.</summary>
    /// <response code="204">Đã đặt lại mật khẩu.</response>
    /// <response code="409">Token không hợp lệ/hết hạn/đã dùng, hoặc mật khẩu không hợp lệ.</response>
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await _reset.ResetPasswordAsync(request.Token, request.NewPassword, request.ConfirmPassword, ct);
        return NoContent();
    }
}
