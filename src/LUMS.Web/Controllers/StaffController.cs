using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

[Authorize(Roles = AppRoles.Staff)]
public class StaffController : Controller
{
    private const int BooksPageSize = 10;

    // Khoá ViewData mà _BookDialog.cshtml đọc để mở lại hộp thoại với dữ liệu đã nhập.
    public const string BookFormKey = "BookForm";
    public const string BookFormIdKey = "BookFormId";
    public const string MergeSuggestionKey = "MergeSuggestion";

    // Khoá TempData: mã bản sao vừa cho mượn, để tô sáng dòng tương ứng ở bảng sách đang mượn.
    private const string CheckedOutCopyKey = "CheckedOutCopyId";

    private readonly IBookService _books;
    private readonly ILoanService _loans;

    public StaffController(IBookService books, ILoanService loans)
    {
        _books = books;
        _loans = loans;
    }

    // GET /Staff/Circulation?readerCode=&tab=muon|tra  (FR-02-01 / FR-02-02, Wireframe 04)
    // Có readerCode → hiện thông tin Độc giả, số sách đang mượn và lý do không được mượn (nếu có).
    public async Task<IActionResult> Circulation(string? readerCode, string? tab, CancellationToken ct)
    {
        if (tab == CirculationViewModel.TabCheckIn)
        {
            return View(new CirculationViewModel { ActiveTab = CirculationViewModel.TabCheckIn });
        }

        return View(await BuildCheckOutModelAsync(readerCode, null, null, ct));
    }

    // POST /Staff/CheckOut  (FR-02-01) — ô mã thẻ Độc giả + ô mã bản sao.
    [HttpPost]
    public async Task<IActionResult> CheckOut(string? readerCode, string? copyId, CancellationToken ct)
    {
        try
        {
            var result = await _loans.CheckOutAsync(readerCode ?? string.Empty, copyId ?? string.Empty, User.GetAccountId(), ct);
            TempData["Flash"] =
                $"Đã cho mượn {result.CopyId} \"{result.BookTitle}\". Hạn trả: {result.DueDate:dd/MM/yyyy}.";
            TempData[CheckedOutCopyKey] = result.CopyId;
            // PRG: giữ Độc giả trên màn hình, ô mã bản sao trống để quét cuốn tiếp theo; F5 không mượn lại.
            return RedirectToAction(nameof(Circulation), new { readerCode = result.Reader.Code });
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            // Giữ nguyên dữ liệu đã nhập, hiện lý do từ chối.
            return View(nameof(Circulation), await BuildCheckOutModelAsync(readerCode, copyId, ex.Message, ct));
        }
    }

    // TODO FR-02-02 (Hảo): thêm [HttpPost] CheckIn(string? copyId) gọi _loans.CheckInAsync(copyId, User.GetAccountId())
    // rồi trả về Circulation với tab = CirculationViewModel.TabCheckIn.


    // GET /Staff/Books?keyword=&category=&status=&pageNumber=
    public async Task<IActionResult> Books(
        string? keyword, string? category, string? status, int pageNumber = 1, CancellationToken ct = default) =>
        View(await BuildBooksModelAsync(keyword, category, status, pageNumber, ct));

    // POST /Staff/CreateBook  (FR-02-03) — form gửi các trường của CreateBookRequest.
    [HttpPost]
    public async Task<IActionResult> CreateBook(CreateBookRequest request, CancellationToken ct)
    {
        try
        {
            var id = await _books.CreateBookAsync(request, ct);
            TempData["Flash"] = $"Đã thêm đầu sách #{id} \"{request.Title.Trim()}\" với {request.CopyCount} bản sao.";
            return RedirectToAction(nameof(Books));
        }
        catch (DuplicateIsbnException ex)
        {
            // Trùng ISBN → hỏi gộp thêm bản sao vào đầu sách cũ (POST MergeCopies).
            var suggestion = await _books.GetMergeSuggestionAsync(request.Isbn, ct);
            if (suggestion is null)
            {
                return await BookFormErrorAsync(request, null, ex, ct);
            }

            ViewData[BookFormKey] = request;
            ViewData[MergeSuggestionKey] = suggestion;
            return View(nameof(Books), await BuildBooksModelAsync(null, null, null, 1, ct));
        }
        catch (DomainException ex)
        {
            return await BookFormErrorAsync(request, null, ex, ct);
        }
    }

    // POST /Staff/UpdateBook  (FR-02-03) — form gửi id + các trường của UpdateBookRequest.
    [HttpPost]
    public async Task<IActionResult> UpdateBook(int id, UpdateBookRequest request, CancellationToken ct)
    {
        try
        {
            await _books.UpdateBookAsync(id, request, ct);
            TempData["Flash"] = $"Đã cập nhật đầu sách #{id} \"{request.Title.Trim()}\".";
        }
        catch (DomainException ex)
        {
            return await BookFormErrorAsync(request, id, ex, ct);
        }
        catch (NotFoundException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Books));
    }

    // POST /Staff/MergeCopies  (FR-02-03) — "Đồng ý gộp" khi thêm sách trùng ISBN: thêm bản sao vào đầu sách cũ.
    [HttpPost]
    public async Task<IActionResult> MergeCopies(int bookId, int copyCount, CancellationToken ct)
    {
        try
        {
            var created = await _books.AddCopiesAsync(bookId, copyCount, ct);
            TempData["Flash"] = $"Đã gộp thêm {created.Count} bản sao vào đầu sách #{bookId} ({created[0]} … {created[^1]}).";
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Books));
    }

    /// <summary>
    /// Trả lại trang danh sách và mở lại hộp thoại với dữ liệu vừa nhập; lỗi hiện dưới ô liên quan
    /// (hoặc ở đầu hộp thoại nếu không xác định được ô).
    /// </summary>
    private async Task<IActionResult> BookFormErrorAsync(UpdateBookRequest request, int? id, DomainException ex, CancellationToken ct)
    {
        ModelState.Clear(); // bỏ lỗi binding mặc định (tiếng Anh), chỉ giữ thông báo của service
        // Khi sửa, gợi ý "thêm bản sao" của DuplicateIsbnException không phù hợp → báo ngắn gọn.
        var message = id is not null && ex is DuplicateIsbnException dup
            ? $"ISBN {dup.Isbn} đã thuộc đầu sách #{dup.ExistingBookId}; không thể đổi sang ISBN của đầu sách khác."
            : ex.Message;
        ModelState.AddModelError(FieldOf(ex), message);
        ViewData[BookFormKey] = request;
        ViewData[BookFormIdKey] = id;
        return View(nameof(Books), await BuildBooksModelAsync(null, null, null, 1, ct));
    }

    /// <summary>Đoán ô bị lỗi từ thông báo của BookService (các thông báo đều mở đầu bằng tên trường).</summary>
    private static string FieldOf(DomainException ex)
    {
        if (ex is DuplicateIsbnException) return nameof(CreateBookRequest.Isbn);

        var map = new (string Prefix, string Field)[]
        {
            ("Tên sách", nameof(CreateBookRequest.Title)),
            ("Tác giả", nameof(CreateBookRequest.Author)),
            ("Thể loại", nameof(CreateBookRequest.Category)),
            ("Vị trí kệ", nameof(CreateBookRequest.ShelfLocation)),
            ("Mã ISBN", nameof(CreateBookRequest.Isbn)),
            ("Số lượng bản sao", nameof(CreateBookRequest.CopyCount))
        };
        return map.FirstOrDefault(m => ex.Message.StartsWith(m.Prefix, StringComparison.Ordinal)).Field ?? string.Empty;
    }

    /// <summary>
    /// Dựng model tab Mượn: tra lại Độc giả (nếu có mã) để luôn hiện số liệu mới nhất.
    /// Lỗi tra Độc giả chỉ hiện khi chưa có lỗi khác (vd lỗi từ CheckOut).
    /// </summary>
    private async Task<CirculationViewModel> BuildCheckOutModelAsync(
        string? readerCode, string? copyId, string? error, CancellationToken ct)
    {
        CirculationReaderDto? reader = null;
        IReadOnlyList<LoanDto> loans = Array.Empty<LoanDto>();

        if (!string.IsNullOrWhiteSpace(readerCode))
        {
            try
            {
                reader = await _loans.GetCirculationReaderAsync(readerCode, ct);
                loans = await _loans.GetActiveLoansAsync(reader.Id, ct);
            }
            catch (Exception ex) when (ex is DomainException or NotFoundException)
            {
                error ??= ex.Message;
            }
        }

        return new CirculationViewModel
        {
            ActiveTab = CirculationViewModel.TabCheckOut,
            ReaderCode = readerCode?.Trim(),
            CopyId = copyId?.Trim(),
            Reader = reader,
            ReaderLoans = loans,
            CheckedOutCopyId = TempData[CheckedOutCopyKey] as string,
            CheckOutError = error
        };
    }

    private async Task<BookSearchViewModel> BuildBooksModelAsync(
        string? keyword, string? category, string? status, int pageNumber, CancellationToken ct)
    {
        var result = await _books.SearchAsync(new BookSearchCriteria
        {
            Keyword = keyword,
            Category = category,
            InStock = BookSearchViewModel.ToInStock(status),
            Page = pageNumber,
            PageSize = BooksPageSize
        }, ct);

        return new BookSearchViewModel
        {
            Keyword = keyword,
            Category = category,
            Status = status,
            Result = result,
            Pager = new PagerViewModel(
                result.Page,
                result.TotalPages,
                "/Staff/Books",
                new Dictionary<string, object?>
                {
                    ["keyword"] = keyword,
                    ["category"] = category,
                    ["status"] = status
                })
        };
    }
}
