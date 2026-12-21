using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

/// <summary>Trang chi tiết một tài khoản (/Admin/AccountDetails/{id}): thông tin và nhật ký hoạt động của riêng tài khoản đó.</summary>
public class AccountDetailsViewModel
{
    public ManagedAccountDto Account { get; init; } = null!;

    public PagedResult<SystemLogDto> Logs { get; init; } = null!;

    public PagerViewModel Pager { get; init; } = null!;
}
