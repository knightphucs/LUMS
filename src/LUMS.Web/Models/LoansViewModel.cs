using LUMS.Core.Dtos;
using LUMS.Web.Presentation;

namespace LUMS.Web.Models;

/// <summary>Danh sách khoản mượn của Thủ thư/Admin (/Staff/Loans) — đích điều hướng từ Dashboard.</summary>
public class LoansViewModel
{
    public LoanListStatus Status { get; init; }
    public string? Keyword { get; init; }
    public int? Year { get; init; }
    public int? Month { get; init; }

    public PagedResult<LoanListItemDto> Result { get; init; } = null!;

    public PagerViewModel Pager { get; init; } = null!;

    /// <summary>Tiêu đề trang theo bộ lọc, ví dụ "Khoản mượn tháng 12/2026 — Quá hạn chưa trả".</summary>
    public string Heading
    {
        get
        {
            var parts = new List<string>();
            if (Month is { } m)
            {
                parts.Add(Year is { } y ? $"tháng {m:00}/{y}" : $"tháng {m:00}");
            }
            else if (Year is { } onlyYear)
            {
                parts.Add($"năm {onlyYear}");
            }

            var text = parts.Count == 0 ? "Khoản mượn" : "Khoản mượn " + string.Join(" ", parts);
            return Status == LoanListStatus.TatCa ? text : $"{text} — {DisplayText.LoanListStatusName(Status)}";
        }
    }
}
