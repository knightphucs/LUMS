using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Danh sách khoản mượn toàn thư viện — Thủ thư và Admin.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/staff/loans")]
[Tags("Staff - Loans")]
[Authorize(Roles = AppRoles.Staff)]
public class StaffLoansApiController : ControllerBase
{
    private readonly ILoanService _loans;

    public StaffLoansApiController(ILoanService loans)
    {
        _loans = loans;
    }

    /// <summary>Tìm khoản mượn theo trạng thái, từ khóa (mã bản sao, tên sách, họ tên/mã thẻ độc giả), năm, tháng.</summary>
    /// <response code="409">Bộ lọc không hợp lệ (trạng thái lạ, tháng ngoài 1–12).</response>
    [HttpGet]
    public async Task<ActionResult<PagedResult<LoanListItemDto>>> Search(
        [FromQuery] LoanListCriteria criteria, CancellationToken ct) =>
        Ok(await _loans.SearchLoansAsync(criteria, ct));
}
