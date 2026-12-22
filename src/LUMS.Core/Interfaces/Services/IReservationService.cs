using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface IReservationService
{
    Task<IReadOnlyList<ReservationDto>> GetMyReservationsAsync(int readerId, CancellationToken ct = default);

    /// <summary>
    /// Lý do Độc giả chưa thể đặt trước đầu sách này (để trang chi tiết sách hiện nút bị vô hiệu kèm lý do);
    /// null nếu đặt trước được. Đầu sách không tồn tại → NotFoundException.
    /// </summary>
    Task<string?> GetReserveBlockedReasonAsync(int readerId, int bookTitleId, CancellationToken ct = default);

    /// <summary>
    /// UC-01-05 / FR-01-05: Độc giả đặt trước một đầu sách mà mọi bản sao đang được mượn hoặc giữ chỗ.
    /// Lượt mới vào cuối hàng chờ với trạng thái "Đang chờ"; ghi SystemLog và lưu trong một giao dịch.
    /// Vi phạm quy định (còn bản sao sẵn sàng, đã đặt trước / đang mượn sách này, đạt MaxReservations…)
    /// → DomainException kèm lý do; đầu sách không tồn tại → NotFoundException.
    /// </summary>
    Task<ReservationDto> ReserveAsync(int readerId, int bookTitleId, CancellationToken ct = default);

    /// <summary>
    /// FR-01-05: Độc giả hủy lượt đặt trước của mình (đang chờ hoặc sẵn sàng nhận sách). Hàng chờ được đánh lại hạng;
    /// nếu lượt bị hủy đang được giữ bản sao thì bản sao chuyển cho người kế tiếp, hoặc về "Sẵn sàng" nếu hết hàng chờ.
    /// </summary>
    Task CancelAsync(int reservationId, int readerId, CancellationToken ct = default);

    /// <summary>
    /// FR-01-05: lượt "Sẵn sàng nhận sách" quá hạn giữ chỗ (HoldUntil đã qua) → "Đã hủy"; bản sao đang giữ chuyển cho
    /// người kế tiếp trong hàng chờ hoặc về "Sẵn sàng". Mỗi lượt ghi một dòng nhật ký; lưu một lần.
    /// Trả về số lượt đã hết hạn.
    /// </summary>
    Task<int> ExpireOverdueHoldsAsync(CancellationToken ct = default);

    /// <summary>
    /// FR-01-05 (phía Thủ thư): xem lượt đặt trước của một Độc giả (theo mã thẻ hoặc email) hoặc của mọi Độc giả
    /// khi <paramref name="readerCode"/> trống. Mới nhất trước, tối đa 100 lượt. Mã không khớp ai → danh sách rỗng.
    /// </summary>
    Task<IReadOnlyList<StaffReservationDto>> SearchAsync(
        string? readerCode, bool activeOnly = true, CancellationToken ct = default);

    /// <summary>
    /// FR-01-05 (phía Thủ thư): hàng chờ còn hiệu lực theo từng đầu sách, lọc theo tên sách và/hoặc mã thẻ, email
    /// Độc giả. Lọc theo Độc giả vẫn giữ nguyên hạng thật trong hàng chờ.
    /// </summary>
    Task<ReservationQueueListDto> GetQueuesAsync(
        string? titleKeyword, string? readerCode, CancellationToken ct = default);
}
