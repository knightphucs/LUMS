using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Đặt trước của Độc giả.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/reservations")]
[Tags("Reservations")]
[Authorize(Roles = AppRoles.Reader)]
public class ReservationsApiController : ControllerBase
{
    private readonly IReservationService _reservations;

    public ReservationsApiController(IReservationService reservations)
    {
        _reservations = reservations;
    }

    /// <summary>Các lượt đặt trước của tôi.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<ReservationDto>>> GetMine(CancellationToken ct) =>
        Ok(await _reservations.GetMyReservationsAsync(User.GetAccountId(), ct));

    /// <summary>Đặt trước một đầu sách đang hết bản sao (FR-01-05). Vi phạm quy định → 409 kèm lý do.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservationDto>> Create(CreateReservationRequest request, CancellationToken ct)
    {
        var created = await _reservations.ReserveAsync(User.GetAccountId(), request.BookTitleId, ct);
        return Created("/api/reservations/mine", created);
    }

    /// <summary>Hủy một lượt đặt trước của tôi (FR-01-05).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await _reservations.CancelAsync(id, User.GetAccountId(), ct);
        return NoContent();
    }
}
