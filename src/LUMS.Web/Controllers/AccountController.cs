using LUMS.Core.Dtos;
using System.Security.Claims;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

public class AccountController : Controller
{
    private readonly IAuthService _auth;
    private readonly IWebHostEnvironment _env;

    public AccountController(IAuthService auth, IWebHostEnvironment env)
    {
        _auth = auth;
        _env = env;
    }

    // GET /Account/Login?returnUrl=
    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(RoleHome.UrlFor(User.GetRoleName()));
        }

        return LoginView(new LoginViewModel { ReturnUrl = returnUrl });
    }

    // POST /Account/Login
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return LoginView(model);
        }

        var result = await _auth.LoginAsync(model.Identifier, model.Password, ct);

        if (!result.Succeeded || result.User is null)
        {
            if (result.IsLockedOut)
            {
                ViewData["IsLockedOut"] = true;
                ViewData["LockoutMinutesRemaining"] = result.LockoutMinutesRemaining;
            }
            else
            {
                ModelState.AddModelError(string.Empty, result.Error ?? "Đăng nhập không thành công.");
            }

            return LoginView(model);
        }

        var user = result.User;
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            AuthCookie.BuildPrincipal(user.Id, user.FullName, user.Role.ToString(), user.Code, user.AvatarImage),
            new AuthenticationProperties { IsPersistent = model.RememberMe });

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return LocalRedirect(model.ReturnUrl);
        }

        return LocalRedirect(RoleHome.UrlFor(user.Role.ToString()));
    }

    // GET /Account/Register
[HttpGet]
public IActionResult Register()
{
    if (User.Identity?.IsAuthenticated == true)
    {
        return LocalRedirect(RoleHome.UrlFor(User.GetRoleName()));
    }

    return View(new RegisterViewModel());
}

// POST /Account/Register
[HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken ct)
{
    if (!ModelState.IsValid)
    {
        return View(model);
    }

    var request = new RegisterRequest(
        model.FullName,
        model.Code,
        model.Email,
        model.Password,
        model.ReaderType);

    var result = await _auth.RegisterAsync(request, ct);

    if (!result.Succeeded)
    {
        ModelState.AddModelError(string.Empty,
            result.Error ?? "Đăng ký không thành công.");

        return View(model);
    }

    TempData["RegisterSuccess"] =
        "Đăng ký thành công! Tài khoản đang chờ Admin xác nhận.";

    return RedirectToAction(nameof(Login));
}

    // GET /Account/Logout — chỉ đăng xuất qua POST, GET quay về trang chủ
    [HttpGet]
    public IActionResult Logout() => RedirectToAction("Index", "Home");

    // POST /Account/Logout
    [HttpPost]
    [ActionName("Logout")]
    public async Task<IActionResult> LogoutPost()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    // GET /Account/Forbidden — trang 403 (AccessDeniedPath của cookie auth)
    public IActionResult Forbidden()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private IActionResult LoginView(LoginViewModel model)
    {
        ViewData["ShowDemoAccounts"] = _env.IsDevelopment();
        return View("Login", model);
    }
}
