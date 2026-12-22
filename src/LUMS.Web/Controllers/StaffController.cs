using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

[Authorize(Roles = AppRoles.Staff)]
[ApiExplorerSettings(IgnoreApi = true)] // controller giao diện (View) — API của Thủ thư nằm ở Controllers/Api, không đưa vào Swagger
public class StaffController : Controller
{
    private const int BooksPageSize = 10;
    private const int LoansPageSize = 15;

    // Khoá ViewData mà _BookDialog.cshtml đọc để mở lại hộp thoại với dữ liệu đã nhập.
    public const string BookFormKey = "BookForm";
    public const string BookFormIdKey = "BookFormId";
    public const string MergeSuggestionKey = "MergeSuggestion";

    private readonly IBookService _books;
    private readonly ILoanService _loans;
    private readonly IFineService _fines;
    private readonly IReservationService _reservations;

    public StaffController(IBookService books, ILoanService loans, IFineService fines, IReservationService reservations)
    {
        _books = books;
        _loans = loans;
        _fines = fines;
        _reservations = reservations;
    }

    // GET /Staff/Tasks — bảng "Việc cần làm hôm nay": quá hạn, giữ chỗ chờ nhận, phiếu phạt chưa thu
    [HttpGet]
    public async Task<IActionResult> Tasks([FromServices] IStaffTaskService tasks, CancellationToken ct) =>
        View(await tasks.GetAsync(ct));

    // GET /Staff/ExportOverdue — danh sách khoản quá hạn ra Excel để nhắc Độc giả
    [HttpGet]
    public async Task<IActionResult> ExportOverdue([FromServices] IExportService exports, CancellationToken ct)
    {
        var file = await exports.ExportOverdueLoansAsync(ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    // GET /Staff/Circulation?readerCode=  (FR-02-01 / FR-02-02, Wireframe 04) — màn hình quầy, danh sách quét trống.
    [HttpGet]
    public async Task<IActionResult> Circulation(string? readerCode, Guid? receiptId, CancellationToken ct) =>
        View(await BuildCirculationModelAsync(readerCode, new List<string>(), null, null, false, ct,
            receipt: CirculationReceiptStore.Find(TempData, receiptId, User.GetAccountId())));

    // FR-02-05: tải biên lai của đúng giao dịch được chọn ở quầy.
    [HttpGet]
    public IActionResult PrintCirculationReceipt(Guid? receiptId)
    {
        var receipt = CirculationReceiptStore.Find(TempData, receiptId, User.GetAccountId());
        if (receipt is null)
        {
            TempData["Error"] = CirculationReceiptStore.MissingMessage;
            return RedirectToAction(nameof(Circulation));
        }

        return File(ReceiptPdf.Render(receipt), ReceiptPdf.ContentType, ReceiptPdf.FileName(receipt));
    }

    /// <summary>
    /// POST /Staff/Circulation — mọi thao tác trên màn hình quầy, danh sách bản sao gửi kèm qua các ô ẩn copyIds:
    /// op = reader (quét thẻ) | add (quét bản sao) | overdue (kiểm tra quá hạn) | confirm (xác nhận giao dịch);
    /// nút "x" gửi remove = mã bản sao cần bỏ khỏi danh sách.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Circulation(
        string? readerCode, List<string>? copyIds, string? scan, string? op, string? remove, CancellationToken ct)
    {
        var cart = (copyIds ?? new List<string>())
            .Select(c => c.Trim()).Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        string? error = null;
        string? keepScan = null;

        if (!string.IsNullOrEmpty(remove))
        {
            cart.RemoveAll(c => string.Equals(c, remove, StringComparison.OrdinalIgnoreCase));
        }
        else if (op == "add")
        {
            var code = scan?.Trim() ?? string.Empty;
            if (code.Length == 0)
            {
                error = "Vui lòng quét hoặc nhập mã bản sao.";
            }
            else if (cart.Contains(code, StringComparer.OrdinalIgnoreCase))
            {
                error = $"Bản sao {code} đã có trong danh sách.";
            }
            else
            {
                // Mã không tồn tại thì báo lỗi và không đưa vào danh sách; các lỗi khác vẫn hiện ở dòng tương ứng.
                var check = await _loans.PreviewCirculationAsync(null, new[] { code }, ct);
                if (check.Items.Count == 1 && !check.Items[0].CopyExists)
                {
                    error = check.Items[0].Problem;
                    keepScan = code;
                }
                else
                {
                    cart.Add(code);
                }
            }
        }
        else if (op == "confirm")
        {
            try
            {
                var result = await _loans.ProcessCirculationAsync(readerCode, cart, User.GetAccountId(), ct);
                var receipt = CirculationReceiptStore.Save(TempData, result, User);
                var parts = new List<string>();
                if (result.CheckOuts.Count > 0) parts.Add($"{result.CheckOuts.Count} mượn");
                if (result.CheckIns.Count > 0) parts.Add($"{result.CheckIns.Count} trả");
                TempData["Flash"] = $"Đã xử lý {receipt.Lines.Count} giao dịch ({string.Join(", ", parts)}).";
                // PRG: F5 không xử lý lại; giữ Độc giả trên màn hình để phục vụ tiếp.
                return RedirectToAction(nameof(Circulation), new { readerCode = result.Reader?.Code, receiptId = receipt.Id });
            }
            catch (NotImplementedException)
            {
                error = "Chức năng trả sách (FR-02-02) đang được phát triển. Hãy bỏ các dòng \"Trả sách\" để xác nhận phần mượn.";
            }
            catch (Exception ex) when (ex is DomainException or NotFoundException)
            {
                error = ex.Message;
            }
        }

        return View(await BuildCirculationModelAsync(readerCode, cart, error, keepScan, op == "overdue", ct));
    }

    // POST /Staff/Circulation/CheckIn - FR-02-02
    [HttpPost("/Staff/Circulation/CheckIn")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(
        string? copyId,
        CancellationToken ct)
    {
        CheckInResult? checkInResult = null;
        CirculationReceipt? receipt = null;
        string? error = null;
        string? scan = copyId?.Trim();

        try
        {
            checkInResult = await _loans.CheckInAsync(
                scan ?? string.Empty,
                User.GetAccountId(),
                ct);
            receipt = CirculationReceiptStore.Save(TempData,
                new CirculationResultDto(null, Array.Empty<CheckOutResult>(), new[] { checkInResult }), User);
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            error = ex.Message;
        }

        var model = await BuildCirculationModelAsync(
            null,
            new List<string>(),
            error,
            error is null ? null : scan,
            false,
            ct,
            checkInResult,
            receipt);

        return View(nameof(Circulation), model);
    }

    // ===================== Hàng chờ đặt trước (FR-01-05) =====================

    // GET /Staff/Reservations?keyword=&readerCode=
    [HttpGet]
    public async Task<IActionResult> Reservations(string? keyword, string? readerCode, CancellationToken ct) =>
        View(new ReservationsViewModel
        {
            Keyword = keyword?.Trim(),
            ReaderCode = readerCode?.Trim(),
            Result = await _reservations.GetQueuesAsync(keyword, readerCode, ct)
        });

    // ===================== Danh sách khoản mượn (đích điều hướng từ Dashboard) =====================

    // GET /Staff/Loans?status=&keyword=&year=&month=&pageNumber=
    [HttpGet]
    public async Task<IActionResult> Loans(
        LoanListStatus status, string? keyword, int? year, int? month, int pageNumber = 1, CancellationToken ct = default)
    {
        try
        {
            var result = await _loans.SearchLoansAsync(new LoanListCriteria
            {
                Status = status,
                Keyword = keyword,
                Year = year,
                Month = month,
                Page = pageNumber,
                PageSize = LoansPageSize
            }, ct);

            return View(new LoansViewModel
            {
                Status = status,
                Keyword = keyword?.Trim(),
                Year = year,
                Month = month,
                Result = result,
                Pager = new PagerViewModel(
                    result.Page,
                    result.TotalPages,
                    "/Staff/Loans",
                    new Dictionary<string, object?>
                    {
                        ["status"] = status == LoanListStatus.TatCa ? null : status.ToString(),
                        ["keyword"] = keyword,
                        ["year"] = year,
                        ["month"] = month
                    })
            });
        }
        catch (DomainException ex)
        {
            // Bộ lọc gõ tay trên URL không hợp lệ (vd tháng 13): quay về danh sách không lọc.
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Loans));
        }
    }

    // GET /Staff/LoanDetails/5 — thông tin đầy đủ của một khoản mượn
    [HttpGet("/Staff/LoanDetails/{id:int}")]
    public async Task<IActionResult> LoanDetails(int id, CancellationToken ct)
    {
        try
        {
            return View(await _loans.GetLoanDetailAsync(id, ct));
        }
        catch (NotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Loans));
        }
    }

    // POST /Staff/ExpireHolds —giải phóng các lượt giữ chỗ đã quá hạn nhận sách (FR-01-05).
    [HttpPost]
    public async Task<IActionResult> ExpireHolds(CancellationToken ct)
    {
        var count = await _reservations.ExpireOverdueHoldsAsync(ct);
        TempData["Flash"] = count == 0
            ? "Không có lượt giữ chỗ nào quá hạn."
            : $"Đã hết hạn {count} lượt giữ chỗ quá hạn; bản sao được trả về kệ hoặc chuyển cho người đặt kế tiếp.";
        return RedirectToAction(nameof(Loans));
    }

    // GET /Staff/Books?keyword=&category=&status=&pageNumber=
    public async Task<IActionResult> Books(
        string? keyword, string? category, string? status, int pageNumber = 1, CancellationToken ct = default) =>
        View(await BuildBooksModelAsync(keyword, category, status, pageNumber, ct));

    // GET /Staff/ExportBooks?keyword=&category=&status=  (FR-02-05) — tải Excel kiểm kê theo đúng bộ lọc đang áp dụng.
    // Service nhận qua [FromServices] để không đổi constructor.
    [HttpGet]
    public async Task<IActionResult> ExportBooks(
        string? keyword, string? category, string? status,
        [FromServices] IInventoryExportService export, CancellationToken ct)
    {
        try
        {
            var file = await export.ExportBooksAsync(new BookSearchCriteria
            {
                Keyword = keyword,
                Category = category,
                InStock = BookSearchViewModel.ToInStock(status)
            }, ct);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (DomainException ex)
        {
            // Không có dữ liệu trong phạm vi chọn → báo "không có gì để xuất" và giữ nguyên bộ lọc.
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Books), new { keyword, category, status });
        }
    }

    // POST /Staff/CreateBook  (FR-02-03) — form gửi các trường của CreateBookRequest.
    [HttpPost]
    [RequestSizeLimit(FormFileExtensions.UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = FormFileExtensions.UploadRequestLimit)]
    public async Task<IActionResult> CreateBook(CreateBookRequest request, IFormFile? coverFile, CancellationToken ct)
    {
        try
        {
            var id = await _books.CreateBookAsync(request, coverFile.ToUpload(), ct);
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
    [RequestSizeLimit(FormFileExtensions.UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = FormFileExtensions.UploadRequestLimit)]
    public async Task<IActionResult> UpdateBook(int id, UpdateBookRequest request, IFormFile? coverFile, CancellationToken ct)
    {
        try
        {
            await _books.UpdateBookAsync(id, request, coverFile.ToUpload(), ct);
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

    // POST /Staff/AddCopies — nút "Thêm bản sao" ở trang chi tiết sách (mua thêm / mua bù sách đã mất).
    [HttpPost]
    public async Task<IActionResult> AddCopies(int bookId, int copyCount, CancellationToken ct)
    {
        try
        {
            var created = await _books.AddCopiesAsync(bookId, copyCount, ct);
            TempData["Flash"] = created.Count == 1
                ? $"Đã thêm bản sao {created[0]}."
                : $"Đã thêm {created.Count} bản sao ({created[0]} … {created[^1]}).";
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction("Details", "Books", new { id = bookId });
    }

    // POST /Staff/RestoreCopy — khôi phục bản sao đã báo mất khi tìm lại được.
    [HttpPost]
    public async Task<IActionResult> RestoreCopy(string copyId, int bookId, CancellationToken ct)
    {
        try
        {
            TempData["Flash"] = await _books.RestoreCopyAsync(copyId, User.GetAccountId(), ct);
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction("Details", "Books", new { id = bookId });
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
    /// Dựng model màn hình quầy: xem trước danh sách quét (chưa lưu), thống kê hôm nay, biên lai vừa in (nếu có).
    /// Mã thẻ Độc giả sai thì báo lỗi nhưng vẫn giữ danh sách (các dòng trả sách vẫn xử lý được).
    /// </summary>
    private async Task<CirculationViewModel> BuildCirculationModelAsync(
    string? readerCode,
    List<string> cart,
    string? error,
    string? scan,
    bool showLoans,
    CancellationToken ct,
    CheckInResult? checkInResult = null,
    CirculationReceipt? receipt = null)
    {
        CirculationPreviewDto preview;
        try
        {
            preview = await _loans.PreviewCirculationAsync(readerCode, cart, ct);
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            error ??= ex.Message;
            preview = await _loans.PreviewCirculationAsync(null, cart, ct);
        }

        IReadOnlyList<LoanDto>? loans = null;
        if (showLoans)
        {
            if (preview.Reader is null)
            {
                error ??= "Quét thẻ Độc giả trước khi kiểm tra quá hạn.";
            }
            else
            {
                loans = await _loans.GetActiveLoansAsync(preview.Reader.Id, ct);
            }
        }

        var reservations = preview.Reader is null
            ? Array.Empty<StaffReservationDto>()
            : await _reservations.SearchAsync(preview.Reader.Code, activeOnly: true, ct);

        return new CirculationViewModel
        {
            ReaderCode = readerCode?.Trim(),
            ReaderReservations = reservations,
            Reader = preview.Reader,
            Items = preview.Items,
            CanConfirm = preview.CanConfirm,
            Scan = scan,
            Error = error,
            CheckInResult = checkInResult,
            ReaderLoans = loans,
            Receipt = receipt,
            Stats = await _loans.GetCirculationStatsAsync(ct)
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

    // ===================== Phạt & Hỏng/Mất (FR-02-04, Wireframe 07) =====================

    // GET /Staff/Fines?copyId=&readerCode=&all=
    [HttpGet]
    public async Task<IActionResult> Fines(string? copyId, string? readerCode, bool all, CancellationToken ct)
    {
        IncidentPreviewDto? preview = null;
        string? error = null;
        if (!string.IsNullOrWhiteSpace(copyId))
        {
            try
            {
                preview = await _fines.GetIncidentPreviewAsync(copyId, ct);
            }
            catch (Exception ex) when (ex is DomainException or NotFoundException)
            {
                error = ex.Message;
            }
        }

        return View(await BuildFinesModelAsync(copyId, preview, error, null, readerCode, all, ct));
    }

    // POST /Staff/RecordIncident — lập phiếu Hỏng/Mất cho bản sao đang được mượn.
    [HttpPost]
    public async Task<IActionResult> RecordIncident(RecordIncidentRequest request, CancellationToken ct)
    {
        try
        {
            var r = await _fines.RecordIncidentAsync(request, User.GetAccountId(), ct);
            var extra = r.OverdueFine > 0 ? $" và phạt trễ hạn {DisplayText.Money(r.OverdueFine)}" : string.Empty;
            TempData["Flash"] =
                $"Đã lập phiếu phạt #{r.FineId} ({DisplayText.FineTypeName(r.Type)}) {DisplayText.Money(r.Amount)}{extra} " +
                $"cho Độc giả {r.ReaderName} ({r.ReaderCode}); bản sao {r.CopyId} chuyển \"{DisplayText.CopyStatusName(r.NewCopyStatus)}\".";

            // Hiện ngay các phiếu chưa thanh toán của Độc giả để thu tiền tại quầy.
            return RedirectToAction(nameof(Fines), new { readerCode = r.ReaderCode });
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            // Hiện lại form với số tiền / ghi chú đã nhập.
            IncidentPreviewDto? preview = null;
            try
            {
                preview = await _fines.GetIncidentPreviewAsync(request.CopyId, ct);
            }
            catch (Exception lookup) when (lookup is DomainException or NotFoundException)
            {
                // Bản sao không còn hợp lệ: chỉ hiện thông báo lỗi.
            }

            return View(nameof(Fines),
                await BuildFinesModelAsync(request.CopyId, preview, ex.Message, request, null, false, ct));
        }
    }

    // POST /Staff/PayFine — đánh dấu đã thu tiền một phiếu phạt.
    [HttpPost]
    public async Task<IActionResult> PayFine(int id, string? readerCode, bool all, CancellationToken ct)
    {
        try
        {
            await _fines.MarkPaidAsync(id, User.GetAccountId(), ct);
            TempData["Flash"] = $"Đã thu tiền phiếu phạt #{id}.";
            TempData["PaidFineId"] = id;
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Fines), new { readerCode, all = all ? true : (bool?)null });
    }

    [HttpGet]
    public async Task<IActionResult> PrintFineReceipt(int id, string? readerCode, bool all, CancellationToken ct)
    {
        try
        {
            var fine = await _fines.GetPaidFineAsync(id, ct);
            return File(ReceiptPdf.Render(fine), ReceiptPdf.ContentType, ReceiptPdf.FileName(fine));
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Fines), new { readerCode, all = all ? true : (bool?)null });
        }
    }

    private async Task<FinesViewModel> BuildFinesModelAsync(
        string? copyId, IncidentPreviewDto? preview, string? error, RecordIncidentRequest? incident,
        string? readerCode, bool all, CancellationToken ct) => new()
    {
        CopyId = copyId?.Trim(),
        Preview = preview,
        IncidentError = error,
        Incident = incident,
        ReaderCode = readerCode?.Trim(),
        ShowAll = all,
        Fines = await _fines.GetFinesAsync(readerCode, unpaidOnly: !all, ct)
    };
}
