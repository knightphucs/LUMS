using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

/// <summary>Lịch sử mượn của Độc giả (/Reader/History).</summary>
public class LoanHistoryViewModel
{
    public PagedResult<LoanHistoryItemDto> Result { get; init; } = null!;

    public PagerViewModel Pager { get; init; } = null!;
}
