using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

public record MonthlyLoanCount(int Year, int Month, int Count);

public record AccountSummaryDto(int Id, string FullName, Role Role, AccountStatus Status);

public record SystemLogDto(DateTime Timestamp, string AccountName, Role AccountRole, string Action);

/// <summary>Tiêu chí xem nhật ký hệ thống (FR-03-04): khoảng ngày (gồm cả ngày cuối) và từ khóa.</summary>
public class SystemLogCriteria
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    /// <summary>Khớp nội dung hành động hoặc họ tên tài khoản thực hiện.</summary>
    public string? Keyword { get; set; }

    /// <summary>Chỉ lấy nhật ký do tài khoản này thực hiện (trang chi tiết tài khoản); null = mọi tài khoản.</summary>
    public int? AccountId { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public record PolicyDto(
    int MaxLoanDays, int MaxBooksPerReader, int MaxReservations, decimal FinePerDay, decimal DamageFee, decimal LossFee);

/// <summary>Cấu hình quy định mới. DamageFee / LossFee (FR-02-04) để trống thì giữ giá trị hiện hành.</summary>
public record UpdatePolicyRequest(
    int MaxLoanDays,
    int MaxBooksPerReader,
    int MaxReservations,
    decimal FinePerDay,
    decimal? DamageFee = null,
    decimal? LossFee = null);

public record AdminDashboardDto(
    int ActiveLoans,
    int OverdueLoans,
    decimal FinesCollectedThisMonth,
    int TotalAccounts,
    IReadOnlyList<MonthlyLoanCount> MonthlyLoans,
    IReadOnlyList<AccountSummaryDto> RecentAccounts,
    IReadOnlyList<SystemLogDto> RecentLogs,
    PolicyDto Policy);
