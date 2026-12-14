using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

[ApiController]
[ApiExceptionFilter]
[Route("api/loans")]
[Tags("Loans")]
[Authorize(Roles = AppRoles.Reader)]
public class LoansApiController : ControllerBase
{
    private readonly ILoanService _loans;

    public LoansApiController(ILoanService loans)
    {
        _loans = loans;
    }

    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<LoanDto>>> GetMine(CancellationToken ct) =>
        Ok(await _loans.GetActiveLoansAsync(User.GetAccountId(), ct));

    /// <summary>Lịch sử mượn, gồm cả sách đã trả (FR-01-03), mới nhất trước.</summary>
    /// <param name="page">Trang (từ 1).</param>
    /// <param name="pageSize">Số dòng mỗi trang (1–50, mặc định 10).</param>
    [HttpGet("history")]
    public async Task<ActionResult<PagedResult<LoanHistoryItemDto>>> GetHistory(
        int page = 1, int pageSize = 10, CancellationToken ct = default) =>
        Ok(await _loans.GetHistoryAsync(User.GetAccountId(), page, pageSize, ct));

    /// <summary>Tổng tiền phạt của Độc giả: phạt quá hạn của sách đang mượn cộng phiếu phạt chưa thanh toán (như trang "Đang mượn").</summary>
    [HttpGet("fines")]
    public async Task<ActionResult<MyFinesDto>> GetFines(CancellationToken ct)
    {
        var readerId = User.GetAccountId();
        var overdue = (await _loans.GetActiveLoansAsync(readerId, ct)).Sum(l => l.OverdueFine);
        var unpaid = await _loans.GetUnpaidFinesAsync(readerId, ct);
        return Ok(new MyFinesDto(overdue, unpaid, overdue + unpaid));
    }

    [HttpPost("{id:int}/renew")]
    public async Task<ActionResult<RenewLoanResult>> Renew(int id, CancellationToken ct) =>
        Ok(await _loans.RenewAsync(id, User.GetAccountId(), ct));
}
