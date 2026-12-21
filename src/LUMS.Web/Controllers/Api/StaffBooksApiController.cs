using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>
/// Quản lý đầu sách của Thủ thư (Admin cũng dùng được). Xem/tìm sách dùng chung <c>GET /api/books</c>.
/// </summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/staff/books")]
[Tags("Staff - Books")]
[Authorize(Roles = AppRoles.Staff)]
public class StaffBooksApiController : ControllerBase
{
    private readonly IBookService _books;

    public StaffBooksApiController(IBookService books)
    {
        _books = books;
    }

    /// <summary>Xuất Excel kiểm kê kho sách theo bộ lọc (FR-02-05); bỏ qua phân trang, tối đa 10.000 dòng.</summary>
    /// <response code="200">Tệp .xlsx.</response>
    /// <response code="409">Không có đầu sách nào phù hợp để xuất.</response>
    [HttpGet("export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Export(
        string? keyword, string? category, bool? inStock,
        [FromServices] IInventoryExportService export, CancellationToken ct)
    {
        var file = await export.ExportBooksAsync(
            new BookSearchCriteria { Keyword = keyword, Category = category, InStock = inStock }, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Thêm đầu sách mới cùng <c>copyCount</c> bản sao (multipart; <c>coverFile</c> là ảnh bìa tùy chọn, tối đa 2 MB).</summary>
    /// <response code="201">Đã tạo; trả Id đầu sách.</response>
    /// <response code="409">Sai đầu vào hoặc trùng ISBN (dùng <c>GET merge-suggestion</c> rồi <c>POST {id}/copies</c> để gộp).</response>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(FormFileExtensions.UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = FormFileExtensions.UploadRequestLimit)]
    [ProducesResponseType<CreatedBookResult>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromForm] CreateBookRequest request, IFormFile? coverFile, CancellationToken ct)
    {
        var cover = coverFile.ToUpload();
        try
        {
            var id = await _books.CreateBookAsync(request, cover, ct);
            return Created($"/api/books/{id}", new CreatedBookResult(id));
        }
        finally
        {
            if (cover is not null)
            {
                await cover.Content.DisposeAsync();
            }
        }
    }

    /// <summary>Sửa thông tin đầu sách (multipart; chọn <c>coverFile</c> để đổi ảnh bìa, hoặc <c>removeCover</c> để gỡ).</summary>
    /// <response code="204">Đã cập nhật.</response>
    /// <response code="404">Không tìm thấy đầu sách.</response>
    /// <response code="409">Sai đầu vào hoặc ISBN trùng đầu sách khác.</response>
    [HttpPut("{id:int}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(FormFileExtensions.UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = FormFileExtensions.UploadRequestLimit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(int id, [FromForm] UpdateBookRequest request, IFormFile? coverFile, CancellationToken ct)
    {
        var cover = coverFile.ToUpload();
        try
        {
            await _books.UpdateBookAsync(id, request, cover, ct);
            return NoContent();
        }
        finally
        {
            if (cover is not null)
            {
                await cover.Content.DisposeAsync();
            }
        }
    }

    /// <summary>Gợi ý gộp khi thêm sách trùng ISBN: trả đầu sách đang dùng ISBN này (404 nếu chưa có).</summary>
    /// <param name="isbn">Mã ISBN cần kiểm tra.</param>
    [HttpGet("merge-suggestion")]
    [ProducesResponseType<MergeSuggestionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MergeSuggestionDto>> GetMergeSuggestion([FromQuery] string isbn, CancellationToken ct)
    {
        var suggestion = await _books.GetMergeSuggestionAsync(isbn, ct);
        return suggestion is null ? NotFound() : Ok(suggestion);
    }

    /// <summary>Thêm bản sao cho đầu sách có sẵn (số thứ tự nối tiếp số lớn nhất hiện có).</summary>
    /// <response code="404">Không tìm thấy đầu sách.</response>
    /// <response code="409">Số lượng không hợp lệ.</response>
    [HttpPost("{id:int}/copies")]
    public async Task<ActionResult<AddCopiesResult>> AddCopies(int id, AddCopiesRequest request, CancellationToken ct) =>
        Ok(new AddCopiesResult(await _books.AddCopiesAsync(id, request.Count, ct)));

    /// <summary>Khôi phục bản sao đã báo mất khi tìm lại được (về Sẵn sàng, hoặc Đang giữ chỗ nếu có người chờ).</summary>
    /// <param name="copyId">Mã bản sao.</param>
    /// <response code="404">Không tìm thấy bản sao.</response>
    /// <response code="409">Bản sao không ở trạng thái Mất.</response>
    [HttpPost("copies/{copyId}/restore")]
    public async Task<ActionResult<RestoreCopyResult>> RestoreCopy(string copyId, CancellationToken ct) =>
        Ok(new RestoreCopyResult(await _books.RestoreCopyAsync(copyId, User.GetAccountId(), ct)));
}
