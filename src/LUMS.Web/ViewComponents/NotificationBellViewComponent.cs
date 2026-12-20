using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.ViewComponents;

/// <summary>Chuông thông báo trên thanh trên cùng cho mọi tài khoản đã đăng nhập, kèm số thông báo chưa đọc.</summary>
public class NotificationBellViewComponent : ViewComponent
{
    private readonly INotificationService _notifications;

    public NotificationBellViewComponent(INotificationService notifications)
    {
        _notifications = notifications;
    }

    // <vc:notification-bell />
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (UserClaimsPrincipal.Identity?.IsAuthenticated != true)
        {
            return Content(string.Empty);
        }

        return View(await _notifications.CountUnreadAsync(UserClaimsPrincipal.GetAccountId(), HttpContext.RequestAborted));
    }
}
