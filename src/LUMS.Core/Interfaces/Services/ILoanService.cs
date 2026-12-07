using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface ILoanService
{
    Task<IReadOnlyList<LoanDto>> GetActiveLoansAsync(int readerId, CancellationToken ct = default);

    Task<RenewLoanResult> RenewAsync(int loanId, int readerId, CancellationToken ct = default);

    /// <summary>
    /// FR-02-01: tra Độc giả theo mã thẻ (hoặc email) để hiện ở quầy: số sách đang mượn, phạt chưa thanh toán,
    /// lý do không được mượn (nếu có). Không tìm thấy / không phải Độc giả → <c>NotFoundException</c>.
    /// </summary>
    Task<CirculationReaderDto> GetCirculationReaderAsync(string readerCode, CancellationToken ct = default);

    /// <summary>
    /// FR-02-01: Thủ thư cho Độc giả mượn một bản sao. Vi phạm quy định → <c>DomainException</c> (thông báo tiếng Việt
    /// hiện thẳng cho thủ thư); không tìm thấy Độc giả / bản sao → <c>NotFoundException</c>. Lưu đúng 1 lần.
    /// </summary>
    Task<CheckOutResult> CheckOutAsync(string readerCode, string copyId, int librarianId, CancellationToken ct = default);

    /// <summary>
    /// FR-02-02 (Hảo): nhận trả một bản sao theo mã. Bản sao về "Sẵn sàng" hoặc "Đang giữ chỗ" nếu có người đặt trước;
    /// trễ hạn → tạo phiếu phạt theo <c>FinePerDay</c>. Lưu đúng 1 lần.
    /// </summary>
    Task<CheckInResult> CheckInAsync(string copyId, int librarianId, CancellationToken ct = default);
}
