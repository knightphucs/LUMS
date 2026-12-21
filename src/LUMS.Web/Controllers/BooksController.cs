using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

public class BooksController : Controller
{
    private const int PageSize = 8;

    private readonly IBookService _books;
    private readonly ILoanService _loans;
    private readonly IReservationService _reservations;
    private readonly IFavoriteService _favorites;

    public BooksController(IBookService books, IReservationService reservations, IFavoriteService favorites, ILoanService loans)
    {
        _books = books;
        _loans = loans;
        _reservations = reservations;
        _favorites = favorites;
    }

    // GET /Books?keyword=&category=&author=&status=&pageNumber=
    public async Task<IActionResult> Index(
        string? keyword, string? category, string? author, string? status, int pageNumber = 1, CancellationToken ct = default)
    {
        var result = await _books.SearchAsync(new BookSearchCriteria
        {
            Keyword = keyword,
            Category = category,
            Author = author,
            InStock = BookSearchViewModel.ToInStock(status),
            Page = pageNumber,
            PageSize = PageSize
        }, ct);

        var model = new BookSearchViewModel
        {
            Keyword = keyword,
            Category = category,
            Author = author,
            Status = status,
            Result = result,
            Pager = new PagerViewModel(
                result.Page,
                result.TotalPages,
                "/Books",
                new Dictionary<string, object?>
                {
                    ["keyword"] = keyword,
                    ["category"] = category,
                    ["author"] = author,
                    ["status"] = status
                })
        };
        return View(model);
    }

    // GET /Books/Details/5
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        try
        {
            var book = await _books.GetDetailAsync(id, ct);

            // FR-01-05: Độc giả đã đặt trước đầu sách này thì hiện trạng thái thay cho nút "Đặt trước".
            ReservationDto? mine = null;
            string? blocked = null;
            var isFavorite = false;
            if (User.IsInRole(AppRoles.Reader))
            {
                var readerId = User.GetAccountId();
                isFavorite = await _favorites.IsFavoriteAsync(readerId, id, ct);
                var reservations = await _reservations.GetMyReservationsAsync(readerId, ct);
                mine = reservations.FirstOrDefault(r => r.BookTitleId == id);
                if (mine is null)
                {
                    blocked = await _reservations.GetReserveBlockedReasonAsync(readerId, id, ct);
                }
            }

            // Chỉ Thủ thư/Admin được thấy ai đang giữ bản sao (thông tin Độc giả không lộ ra OPAC).
            var borrowers = new Dictionary<string, CopyBorrowerDto>();
            if (User.IsInRole(AppRoles.Librarian) || User.IsInRole(AppRoles.Admin))
            {
                foreach (var b in await _loans.GetBorrowersByBookAsync(id, ct))
                {
                    borrowers[b.CopyId] = b;
                }
            }

            return View(new BookDetailsViewModel
            {
                Book = book, MyReservation = mine, ReserveBlockedReason = blocked, IsFavorite = isFavorite, Borrowers = borrowers
            });
        }
        catch (NotFoundException ex)
        {
            // FR-01-02: sách không còn tồn tại / đã bị gỡ → trang lỗi 404 kèm thông báo riêng của sách.
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("~/Views/Home/Error.cshtml", new ErrorViewModel
            {
                Code = StatusCodes.Status404NotFound,
                CustomHeading = "Không tìm thấy sách",
                CustomMessage = ex.Message + " Vui lòng quay lại trang tra cứu để chọn sách khác.",
                RequestId = HttpContext.TraceIdentifier
            });
        }
    }
}
