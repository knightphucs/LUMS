using LUMS.Core.Dtos;
using LUMS.Core.Enums;

namespace LUMS.Web.Models;

/// <summary>Trang chi tiết sách (FR-01-02) kèm trạng thái đặt trước của Độc giả đang xem (FR-01-05).</summary>
public class BookDetailsViewModel
{
    public required BookDetailDto Book { get; init; }

    /// <summary>Lượt đặt trước còn hiệu lực của Độc giả đang đăng nhập cho đầu sách này; null nếu chưa đặt.</summary>
    public ReservationDto? MyReservation { get; init; }

    /// <summary>Lý do Độc giả đang đăng nhập chưa đặt trước được (đang mượn sách này, đạt tối đa…); null = được.</summary>
    public string? ReserveBlockedReason { get; init; }

    /// <summary>Người đang giữ từng bản sao, theo mã bản sao; chỉ Thủ thư/Admin được nạp, Độc giả luôn rỗng.</summary>
    public IReadOnlyDictionary<string, CopyBorrowerDto> Borrowers { get; init; } = new Dictionary<string, CopyBorrowerDto>();

    /// <summary>Độc giả đang đăng nhập đã thêm đầu sách này vào yêu thích.</summary>
    public bool IsFavorite { get; init; }

    /// <summary>Hết bản sao sẵn sàng nhưng vẫn có bản sao đang được mượn / giữ chỗ → hiện nút "Đặt trước".</summary>
    public bool IsReservable =>
        Book.AvailableCopies == 0 &&
        Book.Copies.Any(c => c.Status is CopyStatus.DangDuocMuon or CopyStatus.DangGiuCho);
}
