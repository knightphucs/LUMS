using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Quản lý đặt trước phía Thủ thư (FR-01-05) — Thủ thư và Admin.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/staff/reservations")]
[Tags("Staff - Reservations")]
[Authorize(Roles = AppRoles.Staff)]
public class StaffReservationsApiController : ControllerBase
{
    private readonly IReservationService _reservations;

    public StaffReservationsApiController(IReservationService reservations)
    {
        _reservations = reservations;
    }

    /// <summary>Giải phóng các lượt giữ chỗ đã quá hạn nhận sách: bản sao về kệ hoặc chuyển cho người đặt kế tiếp.</summary>
    [HttpPost("expire-holds")]
    public async Task<ActionResult<ExpireHoldsResult>> ExpireHolds(CancellationToken ct) =>
        Ok(new ExpireHoldsResult(await _reservations.ExpireOverdueHoldsAsync(ct)));
}
