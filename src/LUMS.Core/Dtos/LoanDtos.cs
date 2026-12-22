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
    string? RenewBlockedReason,
    string? CoverImage = null)
{
    public bool CanRenew => RenewBlockedReason is null;
}

/// <summary>Người đang giữ một bản sao (cột "Người mượn" ở trang chi tiết sách, chỉ Thủ thư/Admin thấy).</summary>
public record CopyBorrowerDto(
    string CopyId, int LoanId, string ReaderName, string ReaderCode, DateOnly DueDate, bool IsOverdue);

public record RenewLoanResult(int LoanId, DateOnly NewDueDate, int RenewalCount);

/// <summary>Một lượt đặt trước của Độc giả (UC-01-05). QueuePosition là hạng trong hàng chờ khi "Đang chờ".</summary>
public record ReservationDto(
    int Id,
    int BookTitleId,
    string BookTitle,
    ReservationStatus Status,
    int QueuePosition,
    DateTime ReservedAt,
    DateOnly? HoldUntil);

/// <summary>Một lượt đặt trước hiển thị cho Thủ thư (FR-01-05): kèm Độc giả để biết ai đặt.</summary>
public record StaffReservationDto(
    int Id,
    int BookTitleId,
    string BookTitle,
    string ReaderCode,
    string ReaderName,
    ReservationStatus Status,
    int QueuePosition,
    DateTime ReservedAt,
    DateOnly? HoldUntil);

/// <summary>Hàng chờ còn hiệu lực của một đầu sách: lượt đã giữ chỗ trước, sau đó lượt đang chờ theo hạng (FR-01-05).</summary>
public record ReservationQueueDto(int BookTitleId, string BookTitle, IReadOnlyList<StaffReservationDto> Entries);

/// <summary>Kết quả trang hàng chờ; <paramref name="IsTruncated"/> = còn lượt chưa hiển thị, cần lọc hẹp lại.</summary>
public record ReservationQueueListDto(IReadOnlyList<ReservationQueueDto> Queues, bool IsTruncated);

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
    string? BlockedReason,
    string? AvatarImage = null)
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

/// <summary>Loại giao dịch của một dòng trong danh sách quét ở quầy (Wireframe 04).</summary>
public enum CirculationItemType
{
    Muon,
    Tra
}

/// <summary>
/// Một bản sao trong danh sách chờ xác nhận. Mượn: <see cref="DueDate"/> là hạn trả dự kiến.
/// Trả: <see cref="DueDate"/> là hạn cũ, kèm số ngày trễ và tiền phạt tạm tính. <see cref="Problem"/> khác null = không xử lý được.
/// </summary>
public record CirculationItemDto(
    string CopyId,
    string BookTitle,
    CirculationItemType Type,
    DateOnly? DueDate,
    string? BorrowerName,
    int OverdueDays,
    decimal EstimatedFine,
    string? Problem,
    bool CopyExists = true)
{
    public bool IsValid => Problem is null;
}

/// <summary>Xem trước cả danh sách quét (chưa lưu gì).</summary>
public record CirculationPreviewDto(CirculationReaderDto? Reader, IReadOnlyList<CirculationItemDto> Items)
{
    public bool CanConfirm => Items.Count > 0 && Items.All(i => i.IsValid);
}

/// <summary>Kết quả sau khi "Xác nhận giao dịch".</summary>
public record CirculationResultDto(
    CirculationReaderDto? Reader,
    IReadOnlyList<CheckOutResult> CheckOuts,
    IReadOnlyList<CheckInResult> CheckIns);

/// <summary>Thanh thống kê cuối màn hình quầy.</summary>
public record CirculationStatsDto(int TransactionsToday, int OverdueCount, decimal FinesCollectedToday);
