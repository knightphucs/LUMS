using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Presentation;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Quầy Mượn/Trả của Thủ thư (Admin cũng dùng được).</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/staff/circulation")]
[Tags("Staff - Circulation")]
[Authorize(Roles = AppRoles.Staff)]
public class StaffCirculationApiController : Controller
{
    private readonly ILoanService _loans;

    public StaffCirculationApiController(ILoanService loans)
    {
        _loans = loans;
    }

    /// <summary>Tra Độc giả theo mã thẻ (hoặc email): số sách đang mượn, phạt chưa thanh toán, lý do không được mượn.</summary>
    /// <param name="readerCode">Mã thẻ hoặc email Độc giả.</param>
    [HttpGet("readers/{readerCode}")]
    public async Task<ActionResult<CirculationReaderDto>> GetReader(string readerCode, CancellationToken ct) =>
        Ok(await _loans.GetCirculationReaderAsync(readerCode, ct));

    /// <summary>Các sách Độc giả đang mượn (kiểm tra quá hạn).</summary>
    /// <param name="readerId">Id Độc giả (lấy từ <c>GET readers/{readerCode}</c>).</param>
    [HttpGet("readers/{readerId:int}/loans")]
    public async Task<ActionResult<IReadOnlyList<LoanDto>>> GetReaderLoans(int readerId, CancellationToken ct) =>
        Ok(await _loans.GetActiveLoansAsync(readerId, ct));

    /// <summary>Xem trước danh sách bản sao đã quét: mỗi dòng tự xếp Mượn/Trả, kèm lý do nếu không xử lý được. Không lưu gì.</summary>
    [HttpPost("preview")]
    public async Task<ActionResult<CirculationPreviewDto>> Preview(CirculationRequest request, CancellationToken ct) =>
        Ok(await _loans.PreviewCirculationAsync(request.ReaderCode, request.CopyIds, ct));

    /// <summary>Xác nhận giao dịch: xử lý cả danh sách (trả trước, mượn sau), lưu đúng một lần. Có dòng không hợp lệ thì không lưu gì.</summary>
    /// <response code="409">Có dòng vi phạm quy định.</response>
    [HttpPost("confirm")]
    public async Task<ActionResult<CirculationResultDto>> Confirm(CirculationRequest request, CancellationToken ct)
    {
        var result = await _loans.ProcessCirculationAsync(request.ReaderCode, request.CopyIds, User.GetAccountId(), ct);
        AddReceiptLink(result);
        return Ok(result);
    }

    /// <summary>Cho Độc giả mượn một bản sao.</summary>
    /// <response code="404">Không tìm thấy Độc giả hoặc bản sao.</response>
    /// <response code="409">Vi phạm quy định (bị khóa, mượn đủ số sách, còn phạt...).</response>
    [HttpPost("check-out")]
    public async Task<ActionResult<CheckOutResult>> CheckOut(CheckOutRequest request, CancellationToken ct)
    {
        var checkout = await _loans.CheckOutAsync(request.ReaderCode, request.CopyId, User.GetAccountId(), ct);
        AddReceiptLink(new CirculationResultDto(checkout.Reader, new[] { checkout }, Array.Empty<CheckInResult>()));
        return Ok(checkout);
    }

    /// <summary>Nhận trả một bản sao; trễ hạn thì tạo phiếu phạt.</summary>
    [HttpPost("check-in")]
    public async Task<ActionResult<CheckInResult>> CheckIn(CheckInRequest request, CancellationToken ct)
    {
        var checkIn = await _loans.CheckInAsync(request.CopyId, User.GetAccountId(), ct);
        AddReceiptLink(new CirculationResultDto(null, Array.Empty<CheckOutResult>(), new[] { checkIn }));
        return Ok(checkIn);
    }

    /// <summary>Thống kê hôm nay: số giao dịch, sách quá hạn, tiền phạt đã thu.</summary>
    [HttpGet("stats")]
    public async Task<ActionResult<CirculationStatsDto>> GetStats(CancellationToken ct) =>
        Ok(await _loans.GetCirculationStatsAsync(ct));

    /// <summary>Tải PDF của giao dịch vừa xác nhận (FR-02-05). URL có trong header Link của phản hồi mượn/trả.</summary>
    [HttpGet("receipts/{receiptId:guid}")]
    [Produces(ReceiptPdf.ContentType)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public IActionResult DownloadReceipt(Guid receiptId)
    {
        var receipt = CirculationReceiptStore.Find(TempData, receiptId, User.GetAccountId());
        return receipt is null
            ? Problem(detail: CirculationReceiptStore.MissingMessage, statusCode: StatusCodes.Status404NotFound)
            : File(ReceiptPdf.Render(receipt), ReceiptPdf.ContentType, ReceiptPdf.FileName(receipt));
    }

    private void AddReceiptLink(CirculationResultDto result)
    {
        var receipt = CirculationReceiptStore.Save(TempData, result, User);
        var url = Url.Action(nameof(DownloadReceipt), new { receiptId = receipt.Id });
        Response.Headers.Link = $"<{url}>; rel=\"related\"; type=\"application/pdf\"";
    }
}
