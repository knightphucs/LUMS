using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

/// <summary>Một khoản mượn quá hạn trong bảng việc cần làm của Thủ thư.</summary>
public record TaskOverdueItemDto(string ReaderCode, string ReaderName, string BookTitle, string CopyId, int OverdueDays);

/// <summary>Một lượt giữ chỗ đang chờ Độc giả đến nhận; <see cref="DaysLeft"/> &lt; 0 = đã quá hạn nhận.</summary>
public record TaskHoldItemDto(string ReaderCode, string ReaderName, string BookTitle, DateOnly HoldUntil, int DaysLeft);

/// <summary>Một phiếu phạt chưa thanh toán.</summary>
public record TaskFineItemDto(string ReaderCode, string ReaderName, decimal Amount, FineType Type, DateTime HandledAt);

/// <summary>
/// Bảng "Việc cần làm hôm nay" của Thủ thư: gom các việc tồn đọng từ dữ liệu sẵn có. Mỗi nhóm có tổng số
/// và vài dòng đầu để xử lý ngay; <c>Total*</c> có thể lớn hơn số dòng hiển thị.
/// </summary>
public record StaffTasksDto(
    DateOnly Today,
    int TotalOverdue,
    IReadOnlyList<TaskOverdueItemDto> Overdue,
    int TotalHoldsToCollect,
    int HoldsExpired,
    IReadOnlyList<TaskHoldItemDto> Holds,
    int TotalWaitingReservations,
    int TotalUnpaidFines,
    decimal UnpaidFineAmount,
    IReadOnlyList<TaskFineItemDto> Fines)
{
    public int TotalTasks => TotalOverdue + TotalHoldsToCollect + TotalUnpaidFines;
}
