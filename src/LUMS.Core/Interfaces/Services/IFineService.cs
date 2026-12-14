using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

/// <summary>Xử lý phạt và sách Hỏng/Mất (UC-02-04 / FR-02-04).</summary>
public interface IFineService
{
    /// <summary>
    /// Thông tin bản sao đang được mượn để lập phiếu Hỏng/Mất. Không có bản sao → NotFoundException;
    /// bản sao không có khoản mượn đang mở → DomainException (chỉ ghi nhận cho bản sao đang được mượn).
    /// </summary>
    Task<IncidentPreviewDto> GetIncidentPreviewAsync(string copyId, CancellationToken ct = default);

    /// <summary>
    /// Ghi nhận bản sao Hỏng/Mất: lập phiếu phạt (Hỏng/Mất, "Chưa thanh toán") cho người đang mượn, bản sao chuyển
    /// "Hỏng"/"Mất", khoản mượn được đóng; quá hạn thì lập thêm phiếu phạt trễ hạn. Ghi SystemLog, lưu một lần.
    /// </summary>
    Task<IncidentResultDto> RecordIncidentAsync(RecordIncidentRequest request, int librarianId, CancellationToken ct = default);

    /// <summary>Danh sách phiếu phạt (mới nhất trước), lọc theo mã thẻ / email Độc giả và trạng thái chưa thanh toán.</summary>
    Task<IReadOnlyList<FineDto>> GetFinesAsync(string? readerCode, bool unpaidOnly, CancellationToken ct = default);

    /// <summary>Thông tin phiếu đã thanh toán để xuất biên lai (FR-02-05).</summary>
    Task<FineDto> GetPaidFineAsync(int id, CancellationToken ct = default);

    /// <summary>Đánh dấu đã thu tiền một phiếu phạt → "Đã thanh toán"; ghi SystemLog.</summary>
    Task MarkPaidAsync(int fineId, int librarianId, CancellationToken ct = default);
}
