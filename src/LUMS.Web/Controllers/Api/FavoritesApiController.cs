using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers.Api;

/// <summary>Sách yêu thích của Độc giả.</summary>
[ApiController]
[ApiExceptionFilter]
[Route("api/favorites")]
[Tags("Favorites")]
[Authorize(Roles = AppRoles.Reader)]
public class FavoritesApiController : ControllerBase
{
    private readonly IFavoriteService _favorites;

    public FavoritesApiController(IFavoriteService favorites)
    {
        _favorites = favorites;
    }

    /// <summary>Các đầu sách yêu thích của tôi, mới thêm lên đầu.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<FavoriteDto>>> GetMine(CancellationToken ct) =>
        Ok(await _favorites.GetMyFavoritesAsync(User.GetAccountId(), ct));

    /// <summary>Thêm một đầu sách vào yêu thích. Đã có sẵn thì vẫn trả 204.</summary>
    [HttpPut("{bookId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Add(int bookId, CancellationToken ct)
    {
        await _favorites.AddAsync(User.GetAccountId(), bookId, ct);
        return NoContent();
    }

    /// <summary>Bỏ một đầu sách khỏi yêu thích. Chưa có thì vẫn trả 204.</summary>
    [HttpDelete("{bookId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(int bookId, CancellationToken ct)
    {
        await _favorites.RemoveAsync(User.GetAccountId(), bookId, ct);
        return NoContent();
    }
}
