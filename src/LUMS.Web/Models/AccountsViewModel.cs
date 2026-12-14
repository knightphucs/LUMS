using LUMS.Core.Dtos;
using LUMS.Core.Enums;

namespace LUMS.Web.Models;

/// <summary>Quản lý tài khoản của Admin (/Admin/Accounts, FR-03-01).</summary>
public class AccountsViewModel
{
    public PagedResult<ManagedAccountDto> Result { get; init; } = null!;

    public Role? Role { get; init; }
    public AccountStatus? Status { get; init; }

    public PagerViewModel Pager { get; init; } = null!;

    /// <summary>Giá trị đang nhập trong hộp thoại Tạo/Sửa; null = không mở hộp thoại.</summary>
    public UpdateAccountRequest? Form { get; init; }

    /// <summary>Id tài khoản đang sửa; null = đang tạo mới.</summary>
    public int? EditId { get; init; }

    /// <summary>Trạng thái hiện tại của tài khoản đang sửa (để biết có được chọn "Chờ xác nhận" hay không).</summary>
    public AccountStatus? EditCurrentStatus { get; init; }

    /// <summary>Tài khoản Admin đang đăng nhập — không cho tự khóa / tự bỏ vai trò Admin.</summary>
    public int CurrentAccountId { get; init; }

    public bool IsEditing => EditId is not null;
}
