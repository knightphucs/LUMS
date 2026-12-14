
using System.Security.Claims;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace LUMS.Web.Security;

/// <summary>
/// Dựng ClaimsPrincipal cho cookie đăng nhập; dùng chung khi đăng nhập,
/// đổi ảnh đại diện và cập nhật họ tên.
/// </summary>
public static class AuthCookie
{
    /// <summary>FR-03-01: kiểm tra quyền truy cập hiện hành của mỗi phiên đăng nhập.</summary>
    public static async Task ValidateAccessAsync(CookieValidatePrincipalContext context)
    {
        var user = context.Principal;
        var http = context.HttpContext;
        if (int.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            var accounts = http.RequestServices.GetRequiredService<IAccountRepository>();
            var access = await accounts.GetAccessAsync(id, http.RequestAborted);
            if (access is { Status: AccountStatus.HoatDong } &&
                access.Role.ToString() == user!.GetRoleName() && access.Code == user.GetCode())
                return;
        }

        context.RejectPrincipal();
        await http.SignOutAsync(context.Scheme.Name);
    }

    public static ClaimsPrincipal BuildPrincipal(
        int id,
        string fullName,
        string role,
        string code,
        string? avatarUrl)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, id.ToString()),
            new(ClaimTypes.Name, fullName),
            new(ClaimTypes.Role, role),
            new(LumsClaimTypes.Code, code)
        };

        if (!string.IsNullOrEmpty(avatarUrl))
        {
            claims.Add(new Claim(LumsClaimTypes.Avatar, avatarUrl));
        }

        return new ClaimsPrincipal(
            new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme));
    }

    /// <summary>
    /// Phát lại cookie với ảnh đại diện mới, giữ nguyên các claim khác
    /// và AuthenticationProperties cũ.
    /// </summary>
    public static async Task RefreshAvatarAsync(
        HttpContext http,
        string? avatarUrl)
    {
        var auth = await http.AuthenticateAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);

        if (!auth.Succeeded || auth.Principal is null)
        {
            return;
        }

        var user = auth.Principal;

        var principal = BuildPrincipal(
            user.GetAccountId(),
            user.GetFullName(),
            user.GetRoleName() ?? string.Empty,
            user.GetCode(),
            avatarUrl);

        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            auth.Properties);
    }

    /// <summary>
    /// Phát lại cookie với họ tên mới, giữ nguyên vai trò, mã tài khoản,
    /// ảnh đại diện và AuthenticationProperties cũ.
    /// </summary>
    public static async Task RefreshFullNameAsync(
        HttpContext http,
        string fullName)
    {
        var auth = await http.AuthenticateAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);

        if (!auth.Succeeded || auth.Principal is null)
        {
            return;
        }

        var user = auth.Principal;

        var principal = BuildPrincipal(
            user.GetAccountId(),
            fullName,
            user.GetRoleName() ?? string.Empty,
            user.GetCode(),
            user.FindFirst(LumsClaimTypes.Avatar)?.Value);

        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            auth.Properties);
    }
}
