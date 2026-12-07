using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

public record LoanDto(
    int Id,
    string CopyId,
    string BookTitle,
    DateOnly BorrowedDate,
    DateOnly DueDate,
    int RenewalCount,
    bool IsOverdue,
    decimal OverdueFine,
    string? RenewBlockedReason)
{
    public bool CanRenew => RenewBlockedReason is null;
}

public record RenewLoanResult(int LoanId, DateOnly NewDueDate, int RenewalCount);

public record ReservationDto(int Id, string BookTitle, ReservationStatus Status, int QueuePosition, DateOnly? HoldUntil);

/// <summary>
/// Thông tin Độc giả hiện ở quầy Mượn/Trả (FR-02-01) sau khi quét mã thẻ.
/// <see cref="BlockedReason"/> khác null = không cho mượn thêm (bị khóa, mượn đủ, còn phạt).
/// </summary>
public record CirculationReaderDto(
    int Id,
    string Code,
    string FullName,
    string Email,
    ReaderType? ReaderType,
    AccountStatus Status,
    int ActiveLoanCount,
    int MaxBooksPerReader,
    decimal UnpaidFines,
    string? BlockedReason)
{
    public bool CanBorrow => BlockedReason is null;
}

/// <summary>Kết quả mượn sách thành công (FR-02-01).</summary>
public record CheckOutResult(
    int LoanId,
    string CopyId,
    string BookTitle,
    DateOnly DueDate,
    CirculationReaderDto Reader);

/// <summary>Kết quả trả sách (FR-02-02 — Hảo hiện thực).</summary>
public record CheckInResult(
    int LoanId,
    string CopyId,
    string BookTitle,
    string ReaderName,
    string ReaderCode,
    DateOnly DueDate,
    DateOnly ReturnedDate,
    int OverdueDays,
    decimal FineAmount,
    CopyStatus NewCopyStatus);
