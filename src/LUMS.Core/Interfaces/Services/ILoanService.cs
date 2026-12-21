using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface ILoanService
{
    Task<IReadOnlyList<LoanDto>> GetActiveLoansAsync(int readerId, CancellationToken ct = default);
    Task<decimal> GetUnpaidFinesAsync(int readerId, CancellationToken ct = default);

    /// <summary>
    /// FR-01-03: lịch sử mượn của Độc giả (cả sách đã trả), mới nhất trước, có phân trang.
    /// </summary>
    Task<PagedResult<LoanHistoryItemDto>> GetHistoryAsync(
        int readerId, int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// Danh sách khoản mượn cho Thủ thư/Admin: lọc theo trạng thái, từ khóa, tháng mượn (đích điều hướng của các thẻ,
    /// biểu đồ ở Dashboard). Bộ lọc không hợp lệ → <c>DomainException</c>.
    /// </summary>
    Task<PagedResult<LoanListItemDto>> SearchLoansAsync(LoanListCriteria criteria, CancellationToken ct = default);

    /// <summary>Ai đang giữ các bản sao của một đầu sách (khoản mượn chưa trả) — cho Thủ thư/Admin.</summary>
    Task<IReadOnlyList<CopyBorrowerDto>> GetBorrowersByBookAsync(int bookTitleId, CancellationToken ct = default);

    /// <summary>Chi tiết một khoản mượn cho Thủ thư/Admin. Không tìm thấy → <c>NotFoundException</c>.</summary>
    Task<LoanDetailDto> GetLoanDetailAsync(int loanId, CancellationToken ct = default);

    Task<RenewLoanResult> RenewAsync(int loanId, int readerId, CancellationToken ct = default);

    /// <summary>
    /// FR-02-01: tra Độc giả theo mã thẻ (hoặc email) để hiện ở quầy: số sách đang mượn, phạt chưa thanh toán,
    /// lý do không được mượn (nếu có). Không tìm thấy / không phải Độc giả → <c>NotFoundException</c>.
    /// </summary>
    Task<CirculationReaderDto> GetCirculationReaderAsync(string readerCode, CancellationToken ct = default);

    /// <summary>
    /// Quầy Mượn/Trả (Wireframe 04): xem trước danh sách bản sao đã quét — mỗi dòng tự xếp "Mượn sách"/"Trả sách"
    /// và kèm lý do nếu không xử lý được. Không lưu gì. readerCode có thể trống (chỉ trả sách).
    /// </summary>
    Task<CirculationPreviewDto> PreviewCirculationAsync(
        string? readerCode, IReadOnlyList<string> copyIds, CancellationToken ct = default);

    /// <summary>
    /// "Xác nhận giao dịch": thực hiện cả danh sách (trả trước, mượn sau) và lưu đúng 1 lần. Có dòng không hợp lệ
    /// → <c>DomainException</c>, không lưu gì.
    /// </summary>
    Task<CirculationResultDto> ProcessCirculationAsync(
        string? readerCode, IReadOnlyList<string> copyIds, int librarianId, CancellationToken ct = default);

    /// <summary>Thống kê hôm nay cho thanh cuối màn hình quầy: số giao dịch, sách quá hạn, tiền phạt đã thu.</summary>
    Task<CirculationStatsDto> GetCirculationStatsAsync(CancellationToken ct = default);

    /// <summary>
    /// FR-02-01: Thủ thư cho Độc giả mượn một bản sao. Vi phạm quy định → <c>DomainException</c> (thông báo tiếng Việt
    /// hiện thẳng cho thủ thư); không tìm thấy Độc giả / bản sao → <c>NotFoundException</c>. Lưu đúng 1 lần.
    /// </summary>
    Task<CheckOutResult> CheckOutAsync(string readerCode, string copyId, int librarianId, CancellationToken ct = default);

    /// <summary>
    /// FR-02-02: nhận trả một bản sao theo mã. Bản sao về "Sẵn sàng" hoặc "Đang giữ chỗ" nếu có người đặt trước;
    /// trễ hạn → tạo phiếu phạt theo <c>FinePerDay</c>. Lưu đúng 1 lần. Logic nằm ở <c>LoanService.CheckInCoreAsync</c>
    /// (Hảo hiện thực) — dùng chung cho quầy Mượn/Trả.
    /// </summary>
    Task<CheckInResult> CheckInAsync(string copyId, int librarianId, CancellationToken ct = default);
}
