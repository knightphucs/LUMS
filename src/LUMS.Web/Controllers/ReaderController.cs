using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

[Authorize(Roles = AppRoles.Reader)]
public class ReaderController : Controller
{
    private const int HistoryPageSize = 10;

    private readonly ILoanService _loans;
    private readonly IReservationService _reservations;
    private readonly IFavoriteService _favorites;

    public ReaderController(ILoanService loans, IReservationService reservations, IFavoriteService favorites)
    {
        _loans = loans;
        _reservations = reservations;
        _favorites = favorites;
    }

    // GET /Reader/MyLoans
    public async Task<IActionResult> MyLoans(CancellationToken ct)
    {
        var readerId = User.GetAccountId();
        var activeLoans = await _loans.GetActiveLoansAsync(readerId, ct);
        var unpaidFines = await _loans.GetUnpaidFinesAsync(readerId, ct);

        var model = new MyLoansViewModel
        {
            Loans = activeLoans,
            Reservations = await _reservations.GetMyReservationsAsync(readerId, ct),
            TotalFine = activeLoans.Sum(l => l.OverdueFine) + unpaidFines
        };
        return View(model);
    }

    // GET /Reader/History?pageNumber= — lịch sử mượn, gồm cả sách đã trả (FR-01-03)
    public async Task<IActionResult> History(int pageNumber = 1, CancellationToken ct = default)
    {
        var result = await _loans.GetHistoryAsync(User.GetAccountId(), pageNumber, HistoryPageSize, ct);
        return View(new LoanHistoryViewModel
        {
            Result = result,
            Pager = new PagerViewModel(result.Page, result.TotalPages, "/Reader/History", new Dictionary<string, object?>())
        });
    }

    // GET /Reader/ExportHistory — tải lịch sử mượn ra Excel
    [HttpGet]
    public async Task<IActionResult> ExportHistory([FromServices] IExportService exports, CancellationToken ct)
    {
        var file = await exports.ExportLoanHistoryAsync(User.GetAccountId(), ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    // GET /Reader/DueCalendar?loanId= — tải lịch .ics hạn trả (một cuốn hoặc tất cả sách đang mượn)
    [HttpGet]
    public async Task<IActionResult> DueCalendar(int? loanId, [FromServices] IExportService exports, CancellationToken ct)
    {
        try
        {
            var file = await exports.ExportDueCalendarAsync(User.GetAccountId(), loanId, ct);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(MyLoans));
        }
    }

    // GET /Reader/Reservations — xem / hủy đặt trước (FR-01-05)
    public async Task<IActionResult> Reservations(CancellationToken ct)
    {
        var model = await _reservations.GetMyReservationsAsync(User.GetAccountId(), ct);
        return View(model);
    }

    // POST /Reader/Reserve — nút "Đặt trước" ở trang chi tiết sách (UC-01-05)
    [HttpPost]
    public async Task<IActionResult> Reserve(int bookId, CancellationToken ct)
    {
        try
        {
            var created = await _reservations.ReserveAsync(User.GetAccountId(), bookId, ct);
            TempData["Flash"] =
                $"Đã đặt trước \"{created.BookTitle}\". Bạn đang ở hạng {created.QueuePosition} trong hàng chờ; " +
                "khi sách được trả, lượt của bạn sẽ chuyển \"Sẵn sàng nhận sách\".";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        catch (NotFoundException)
        {
            // Trang chi tiết tự hiện trang 404 "Không tìm thấy sách"; không đặt TempData để thông báo không rò sang trang khác.
        }

        return RedirectToAction("Details", "Books", new { id = bookId });
    }

    // POST /Reader/CancelReservation
    [HttpPost]
    public async Task<IActionResult> CancelReservation(int id, CancellationToken ct)
    {
        try
        {
            await _reservations.CancelAsync(id, User.GetAccountId(), ct);
            TempData["Flash"] = "Đã hủy lượt đặt trước.";
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException or ForbiddenException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Reservations));
    }

    // GET /Reader/Favorites — danh sách sách yêu thích
    public async Task<IActionResult> Favorites(CancellationToken ct)
    {
        var model = await _favorites.GetMyFavoritesAsync(User.GetAccountId(), ct);
        return View(model);
    }

    // POST /Reader/AddFavorite — nút "Thêm yêu thích" ở trang chi tiết sách
    [HttpPost]
    public async Task<IActionResult> AddFavorite(int bookId, CancellationToken ct)
    {
        try
        {
            await _favorites.AddAsync(User.GetAccountId(), bookId, ct);
            TempData["Flash"] = "Đã thêm vào danh sách yêu thích.";
        }
        catch (NotFoundException)
        {
            // Trang chi tiết tự hiện 404 "Không tìm thấy sách".
        }

        return RedirectToAction("Details", "Books", new { id = bookId });
    }

    // POST /Reader/RemoveFavorite — bỏ yêu thích từ trang chi tiết sách hoặc từ danh sách yêu thích
    [HttpPost]
    public async Task<IActionResult> RemoveFavorite(int bookId, string? returnTo, CancellationToken ct)
    {
        await _favorites.RemoveAsync(User.GetAccountId(), bookId, ct);
        TempData["Flash"] = "Đã bỏ khỏi danh sách yêu thích.";

        return returnTo == "list"
            ? RedirectToAction(nameof(Favorites))
            : RedirectToAction("Details", "Books", new { id = bookId });
    }
}
