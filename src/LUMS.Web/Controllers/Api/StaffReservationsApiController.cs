using LUMS.Core.Dtos;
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

    /// <summary>Xem lượt đặt trước (mới nhất trước, tối đa 100): của một Độc giả theo mã thẻ/email, hoặc của mọi Độc giả.</summary>
    /// <param name="readerCode">Mã thẻ hoặc email Độc giả; bỏ trống = mọi Độc giả. Không khớp ai → danh sách rỗng.</param>
    /// <param name="activeOnly">Chỉ lượt còn hiệu lực — Đang chờ / Sẵn sàng nhận sách (mặc định true).</param>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StaffReservationDto>>> Search(
        string? readerCode, bool activeOnly = true, CancellationToken ct = default) =>
        Ok(await _reservations.SearchAsync(readerCode, activeOnly, ct));

    /// <summary>Giải phóng các lượt giữ chỗ đã quá hạn nhận sách: bản sao về kệ hoặc chuyển cho người đặt kế tiếp.</summary>
    [HttpPost("expire-holds")]
    public async Task<ActionResult<ExpireHoldsResult>> ExpireHolds(CancellationToken ct) =>
        Ok(new ExpireHoldsResult(await _reservations.ExpireOverdueHoldsAsync(ct)));
}
