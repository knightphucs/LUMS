using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

/// <summary>Trung tâm thông báo của mọi vai trò: Độc giả (mượn/trả, nhắc hạn, đặt trước, phiếu phạt), Thủ thư/Admin (quá hạn, tài khoản chờ duyệt, sách hỏng/mất).</summary>
[Authorize]
public class NotificationsController : Controller
{
    private const int PageSize = 10;

    private readonly INotificationService _notifications;

    public NotificationsController(INotificationService notifications)
    {
        _notifications = notifications;
    }

    // GET /Notifications?pageNumber=
    public async Task<IActionResult> Index(int pageNumber = 1, CancellationToken ct = default)
    {
        var accountId = User.GetAccountId();
        var result = await _notifications.GetMineAsync(accountId, pageNumber, PageSize, ct);
        return View(new NotificationsViewModel
        {
            Result = result,
            Unread = await _notifications.CountUnreadAsync(accountId, ct),
            Pager = new PagerViewModel(result.Page, result.TotalPages, "/Notifications", new Dictionary<string, object?>())
        });
    }

    // POST /Notifications/Open/{id} — đánh dấu đã đọc rồi chuyển tới trang liên quan.
    [HttpPost]
    public async Task<IActionResult> Open(int id, CancellationToken ct)
    {
        try
        {
            var url = await _notifications.OpenAsync(id, User.GetAccountId(), ct);
            return !string.IsNullOrEmpty(url) && Url.IsLocalUrl(url) ? LocalRedirect(url) : RedirectToAction(nameof(Index));
        }
        catch (NotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (ForbiddenException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    // POST /Notifications/MarkAllRead
    [HttpPost]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var count = await _notifications.MarkAllReadAsync(User.GetAccountId(), ct);
        TempData["Flash"] = count == 0 ? "Không có thông báo chưa đọc." : $"Đã đánh dấu {count} thông báo là đã đọc.";
        return RedirectToAction(nameof(Index));
    }
}
