using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Phạt và sách Hỏng/Mất (FR-02-04) — Thủ thư và Admin.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/staff/fines")]
[Tags("Staff - Fines")]
[Authorize(Roles = AppRoles.Staff)]
public class StaffFinesApiController : ControllerBase
{
    private readonly IFineService _fines;

    public StaffFinesApiController(IFineService fines)
    {
        _fines = fines;
    }

    /// <summary>Danh sách phiếu phạt (mới nhất trước, tối đa 100).</summary>
    /// <param name="readerCode">Mã thẻ hoặc email Độc giả; bỏ trống = mọi Độc giả.</param>
    /// <param name="unpaidOnly">Chỉ phiếu chưa thanh toán (mặc định true).</param>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FineDto>>> GetFines(
        string? readerCode, bool unpaidOnly = true, CancellationToken ct = default) =>
        Ok(await _fines.GetFinesAsync(readerCode, unpaidOnly, ct));

    /// <summary>Thông tin bản sao đang được mượn để ghi nhận Hỏng/Mất: người mượn, phạt trễ hạn kèm theo, phí mặc định.</summary>
    /// <response code="409">Bản sao không có ai đang mượn.</response>
    [HttpGet("incidents/{copyId}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IncidentPreviewDto>> GetIncidentPreview(string copyId, CancellationToken ct) =>
        Ok(await _fines.GetIncidentPreviewAsync(copyId, ct));

    /// <summary>Ghi nhận bản sao Hỏng/Mất: lập phiếu phạt, bản sao chuyển "Hỏng"/"Mất", đóng khoản mượn.</summary>
    /// <response code="409">Vi phạm quy tắc (bản sao không được mượn, số tiền không hợp lệ...).</response>
    [HttpPost("incidents")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IncidentResultDto>> RecordIncident(RecordIncidentApiRequest request, CancellationToken ct)
    {
        var amount = request.Amount;
        if (amount is null)
        {
            var preview = await _fines.GetIncidentPreviewAsync(request.CopyId, ct);
            amount = preview.DefaultFee(request.Type);
        }

        var result = await _fines.RecordIncidentAsync(new RecordIncidentRequest
        {
            CopyId = request.CopyId,
            Type = request.Type,
            Amount = amount.Value,
            Note = request.Note
        }, User.GetAccountId(), ct);

        return Created($"/api/staff/fines?readerCode={Uri.EscapeDataString(result.ReaderCode)}", result);
    }

    /// <summary>Đánh dấu đã thu tiền phiếu phạt → "Đã thanh toán".</summary>
    /// <response code="409">Phiếu đã được thanh toán trước đó.</response>
    [HttpPost("{id:int}/pay")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Pay(int id, CancellationToken ct)
    {
        await _fines.MarkPaidAsync(id, User.GetAccountId(), ct);
        return NoContent();
    }

    /// <summary>Tải biên lai PDF của phiếu phạt đã thanh toán (FR-02-05).</summary>
    [HttpGet("{id:int}/receipt")]
    [Produces(ReceiptPdf.ContentType)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> DownloadReceipt(int id, CancellationToken ct)
    {
        var fine = await _fines.GetPaidFineAsync(id, ct);
        return File(ReceiptPdf.Render(fine), ReceiptPdf.ContentType, ReceiptPdf.FileName(fine));
    }
}
