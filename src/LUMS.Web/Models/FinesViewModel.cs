using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

/// <summary>Màn hình Phạt &amp; Hỏng/Mất của Thủ thư (FR-02-04, Wireframe 07).</summary>
public class FinesViewModel
{
    /// <summary>Mã bản sao đang tra để ghi nhận Hỏng/Mất.</summary>
    public string? CopyId { get; init; }

    /// <summary>Thông tin bản sao đang được mượn (null khi chưa tra hoặc tra lỗi).</summary>
    public IncidentPreviewDto? Preview { get; init; }

    /// <summary>Lỗi khi tra bản sao / lập phiếu (hiện trong khung ghi nhận).</summary>
    public string? IncidentError { get; init; }

    /// <summary>Giá trị form lập phiếu (giữ lại số tiền / ghi chú đã nhập khi lỗi).</summary>
    public RecordIncidentRequest? Incident { get; init; }

    /// <summary>Bộ lọc danh sách phiếu phạt: mã thẻ / email Độc giả.</summary>
    public string? ReaderCode { get; init; }

    /// <summary>true = hiện cả phiếu đã thanh toán; mặc định chỉ phiếu chưa thanh toán.</summary>
    public bool ShowAll { get; init; }

    public IReadOnlyList<FineDto> Fines { get; init; } = Array.Empty<FineDto>();

    public decimal UnpaidTotal => Fines.Where(f => f.PaymentStatus == Core.Enums.PaymentStatus.ChuaThanhToan).Sum(f => f.Amount);
}
