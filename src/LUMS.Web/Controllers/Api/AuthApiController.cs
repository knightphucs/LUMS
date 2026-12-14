using System.Security.Claims;
using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Đăng nhập / đăng xuất bằng cookie phiên — dùng chung cho mọi vai trò.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/auth")]
[Tags("Auth")]
public class AuthApiController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthApiController(IAuthService auth)
    {
        _auth = auth;
    }

    /// <summary>Đăng nhập; thành công thì trình duyệt nhận cookie <c>lums.auth</c> dùng cho các API còn lại.</summary>
    /// <response code="200">Đăng nhập thành công.</response>
    /// <response code="401">Sai thông tin đăng nhập.</response>
    /// <response code="423">Tài khoản đang bị tạm khóa do nhập sai mật khẩu nhiều lần.</response>
    [HttpPost("login")]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<ActionResult<CurrentUserDto>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await _auth.LoginAsync(request.Identifier, request.Password, ct);

        if (!result.Succeeded || result.User is null)
        {
            var status = result.IsLockedOut ? StatusCodes.Status423Locked : StatusCodes.Status401Unauthorized;
            return Problem(
                detail: result.Error ?? "Đăng nhập không thành công.",
                statusCode: status,
                title: result.IsLockedOut ? "Tài khoản tạm khóa" : "Đăng nhập thất bại");
        }

        var user = result.User;
        var principal = AuthCookie.BuildPrincipal(user.Id, user.FullName, user.Role.ToString(), user.Code, user.AvatarImage);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = request.RememberMe });

        // Token CSRF cũ gắn với người dùng ẩn danh → phát lại để các POST tiếp theo (kể cả từ Swagger UI) hợp lệ.
        HttpContext.User = principal;
        CsrfCookie.Issue(HttpContext);

        return Ok(new CurrentUserDto(user.Id, user.FullName, user.Code, user.Role.ToString(), user.AvatarImage));
    }

    /// <summary>Đăng ký tài khoản Độc giả (FR-00-02) — không cần đăng nhập. Tài khoản chờ Admin duyệt mới đăng nhập được.</summary>
    /// <response code="201">Đã tạo tài khoản, đang chờ xác nhận.</response>
    /// <response code="400">Thiếu thông tin, mật khẩu xác nhận không khớp hoặc dữ liệu không hợp lệ.</response>
    /// <response code="409">Mã hoặc email đã được sử dụng.</response>
    [HttpPost("register")]
    [ProducesResponseType<RegisterApiResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterApiRequest request, CancellationToken ct)
    {
        if (request.Password != request.ConfirmPassword)
            return Problem(detail: "Mật khẩu xác nhận không khớp.", statusCode: StatusCodes.Status400BadRequest, title: "Dữ liệu không hợp lệ");

        var result = await _auth.RegisterAsync(
            new RegisterRequest(request.FullName, request.Code, request.Email, request.Password, request.ReaderType), ct);

        if (!result.Succeeded)
        {
            var error = result.Error ?? "Đăng ký không thành công.";
            if (result.IsConflict)
                throw new DomainException(error);   // → 409 qua ApiExceptionFilter
            return Problem(detail: error, statusCode: StatusCodes.Status400BadRequest, title: "Dữ liệu không hợp lệ");
        }

        return StatusCode(StatusCodes.Status201Created,
            new RegisterApiResponse("Đăng ký thành công! Tài khoản đang chờ Admin xác nhận."));
    }

    /// <summary>Đăng xuất (xóa cookie phiên).</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
        CsrfCookie.Issue(HttpContext);

        return NoContent();
    }

    /// <summary>Thông tin người đang đăng nhập (từ cookie phiên) — tiện kiểm tra vai trò hiện tại.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    public ActionResult<CurrentUserDto> Me() =>
        Ok(new CurrentUserDto(User.GetAccountId(), User.GetFullName(), User.GetCode(), User.GetRoleName() ?? string.Empty, User.GetAvatarUrl()));
}
