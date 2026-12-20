using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Gợi ý sách cho Độc giả.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/recommendations")]
[Tags("Recommendations")]
[Authorize(Roles = AppRoles.Reader)]
public class RecommendationsApiController : ControllerBase
{
    private readonly IRecommendationService _recommendations;

    public RecommendationsApiController(IRecommendationService recommendations)
    {
        _recommendations = recommendations;
    }

    /// <summary>
    /// Sách gợi ý cho tôi: cùng thể loại / tác giả với sách đã mượn và yêu thích, bỏ sách đã mượn;
    /// thiếu thì bổ sung sách được mượn nhiều. <c>take</c> từ 1 đến 12 (mặc định 6).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BookSummaryDto>>> Get([FromQuery] int take = 6, CancellationToken ct = default) =>
        Ok(await _recommendations.GetForReaderAsync(User.GetAccountId(), take, ct));
}
