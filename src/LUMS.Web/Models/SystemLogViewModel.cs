using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

/// <summary>Trang Nhật ký hệ thống đầy đủ của Admin (/Admin/SystemLog, FR-03-04).</summary>
public class SystemLogViewModel
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public string? Keyword { get; init; }

    public PagedResult<SystemLogDto> Result { get; init; } = null!;

    public PagerViewModel Pager { get; init; } = null!;
}
