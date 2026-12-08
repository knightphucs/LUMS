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
}
