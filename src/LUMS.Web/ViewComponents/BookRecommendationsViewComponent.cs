using LUMS.Core.Interfaces.Services;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.ViewComponents;

/// <summary>Lưới "Gợi ý cho bạn" trên trang Độc giả; không có gợi ý (hoặc chưa đăng nhập) thì không hiện gì.</summary>
public class BookRecommendationsViewComponent : ViewComponent
{
    private readonly IRecommendationService _recommendations;

    public BookRecommendationsViewComponent(IRecommendationService recommendations)
    {
        _recommendations = recommendations;
    }

    // <vc:book-recommendations take="4" />
    public async Task<IViewComponentResult> InvokeAsync(int take = 4)
    {
        if (UserClaimsPrincipal.Identity?.IsAuthenticated != true)
        {
            return Content(string.Empty);
        }

        var items = await _recommendations.GetForReaderAsync(
            UserClaimsPrincipal.GetAccountId(), take, HttpContext.RequestAborted);
        return items.Count == 0 ? Content(string.Empty) : View(items);
    }
}
