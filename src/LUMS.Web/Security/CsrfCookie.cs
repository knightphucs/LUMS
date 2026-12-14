using Microsoft.AspNetCore.Antiforgery;

namespace LUMS.Web.Security;

/// <summary>
/// Phát cookie XSRF-TOKEN để script (và Swagger UI) gửi lại qua header X-CSRF-TOKEN.
/// Token gắn với người dùng hiện tại nên phải phát lại sau khi đăng nhập/đăng xuất.
/// </summary>
public static class CsrfCookie
{
    public const string Name = "XSRF-TOKEN";

    public static void Issue(HttpContext context)
    {
        var tokens = context.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(context);
        context.Response.Cookies.Append(Name, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            IsEssential = true
        });
    }
}
