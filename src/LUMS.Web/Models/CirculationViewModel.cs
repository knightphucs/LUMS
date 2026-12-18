using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

/// <summary>
/// Màn hình quầy Mượn/Trả (Wireframe 04): trái là thẻ Độc giả (Bước 1), phải là danh sách bản sao đã quét (Bước 2)
/// chờ "Xác nhận giao dịch". Danh sách được giữ trong các ô ẩn <c>copyIds</c> của form (không lưu phía server).
/// </summary>
public class CirculationViewModel
{
    public string? ReaderCode { get; init; }

    /// <summary>Độc giả đã quét thẻ (null khi chưa quét / không tìm thấy — vẫn nhận trả sách được).</summary>
    public CirculationReaderDto? Reader { get; init; }

    public IReadOnlyList<CirculationItemDto> Items { get; init; } = Array.Empty<CirculationItemDto>();

    public bool CanConfirm { get; init; }

    /// <summary>Giá trị ô quét bản sao được giữ lại khi quét lỗi.</summary>
    public string? Scan { get; init; }

    public string? Error { get; init; }
    public CheckInResult? CheckInResult { get; init; }

    /// <summary>Sách đang mượn của Độc giả — chỉ có khi bấm "Kiểm tra quá hạn".</summary>
    public IReadOnlyList<LoanDto>? ReaderLoans { get; init; }

    /// <summary>Lượt đặt trước còn hiệu lực của Độc giả đã quét thẻ (FR-01-05) — để Thủ thư biết sách nào đang chờ họ.</summary>
    public IReadOnlyList<StaffReservationDto> ReaderReservations { get; init; } = Array.Empty<StaffReservationDto>();

    /// <summary>Biên lai của giao dịch vừa xác nhận (để xem và "In biên lai").</summary>
    public CirculationReceipt? Receipt { get; init; }

    public CirculationStatsDto Stats { get; init; } = new(0, 0, 0m);
}
