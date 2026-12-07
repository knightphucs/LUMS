using LUMS.Core.Dtos;

namespace LUMS.Web.Models;

/// <summary>Trang quầy Mượn/Trả (Wireframe 04): tab Mượn (FR-02-01) và tab Trả (FR-02-02).</summary>
public class CirculationViewModel
{
    public const string TabCheckOut = "muon";
    public const string TabCheckIn = "tra";

    /// <summary>Tab đang mở: <see cref="TabCheckOut"/> hoặc <see cref="TabCheckIn"/>.</summary>
    public string ActiveTab { get; init; } = TabCheckOut;

    // --- Tab Mượn ---
    public string? ReaderCode { get; init; }
    public string? CopyId { get; init; }

    /// <summary>Độc giả vừa quét mã thẻ (null khi chưa quét hoặc không tìm thấy).</summary>
    public CirculationReaderDto? Reader { get; init; }

    /// <summary>Sách Độc giả đang mượn (kể cả cuốn vừa cho mượn).</summary>
    public IReadOnlyList<LoanDto> ReaderLoans { get; init; } = Array.Empty<LoanDto>();

    /// <summary>Mã bản sao vừa cho mượn thành công (tô sáng dòng có ngày hết hạn mới).</summary>
    public string? CheckedOutCopyId { get; init; }

    /// <summary>Lý do từ chối / lỗi của tab Mượn.</summary>
    public string? CheckOutError { get; init; }

    public bool IsCheckIn => ActiveTab == TabCheckIn;
}
