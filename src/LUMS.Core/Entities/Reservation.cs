using LUMS.Core.Enums;

namespace LUMS.Core.Entities;

public class Reservation
{
    /// <summary>Số ngày giữ bản sao cho Độc giả sau khi lượt đặt trước chuyển "Sẵn sàng nhận sách" (FR-01-05).</summary>
    public const int HoldDays = 3;

    public int Id { get; set; }

    public int BookTitleId { get; set; }
    public BookTitle BookTitle { get; set; } = null!;

    public int ReaderId { get; set; }
    public Account Reader { get; set; } = null!;

    public DateTime ReservedAt { get; set; }

    public int QueuePosition { get; set; }

    public ReservationStatus Status { get; set; }
    public DateOnly? HoldUntil { get; set; }

    /// <summary>Lượt đặt trước còn hiệu lực: đang chờ hoặc đã sẵn sàng nhận sách.</summary>
    public bool IsActive => Status is ReservationStatus.DangCho or ReservationStatus.SanSangNhanSach;
}
