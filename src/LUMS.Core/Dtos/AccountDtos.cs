using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

public record ManagedAccountDto(
    int Id, string FullName, string Email, string Code, Role Role,
    AccountStatus Status, ReaderType? ReaderType, DateTime CreatedAt);

/// <summary>Kết quả duyệt hàng loạt: số tài khoản được duyệt và số bị bỏ qua.</summary>
public record BulkApproveResult(int Approved, int Skipped);

public record AccountAccessDto(Role Role, AccountStatus Status, string Code);

public class AccountSearchCriteria
{
    public Role? Role { get; set; }
    public AccountStatus? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class UpdateAccountRequest
{
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Code { get; set; }
    public Role? Role { get; set; }
    public AccountStatus? Status { get; set; }
    public ReaderType? ReaderType { get; set; }
}

public class CreateAccountRequest : UpdateAccountRequest
{
    public CreateAccountRequest() => Status = AccountStatus.HoatDong;

    public string? Password { get; set; }
}
