using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

/// <summary>
/// Thông tin bản sao đang được mượn để Thủ thư ghi nhận Hỏng/Mất (FR-02-04, Wireframe 07): người mượn, hạn trả,
/// phạt trễ hạn sẽ phát sinh kèm theo và phí mặc định theo Quy định.
/// </summary>
public record IncidentPreviewDto(
    string CopyId,
    string BookTitle,
    int LoanId,
    string ReaderCode,
    string ReaderName,
    DateOnly DueDate,
    int OverdueDays,
    decimal OverdueFine,
    decimal DamageFee,
    decimal LossFee)
{
    public decimal DefaultFee(FineType type) => type == FineType.Mat ? LossFee : DamageFee;
}

/// <summary>
/// Thủ thư ghi nhận bản sao bị Hỏng/Mất (FR-02-04). Amount là số tiền Thủ thư xác nhận (mặc định theo Quy định,
/// được chỉnh). Là class (không phải positional record) để MVC model binding đọc được từ form.
/// </summary>
public class RecordIncidentRequest
{
    public const int NoteMaxLength = 500;

    public string CopyId { get; set; } = string.Empty;
    public FineType Type { get; set; } = FineType.Hong;
    public decimal Amount { get; set; }
    public string? Note { get; set; }
}

/// <summary>Kết quả ghi nhận Hỏng/Mất: phiếu phạt sự cố và (nếu quá hạn) phiếu phạt trễ hạn đi kèm.</summary>
public record IncidentResultDto(
    int FineId,
    string CopyId,
    string BookTitle,
    string ReaderCode,
    string ReaderName,
    FineType Type,
    decimal Amount,
    decimal OverdueFine,
    CopyStatus NewCopyStatus)
{
    public decimal Total => Amount + OverdueFine;
}

/// <summary>Một phiếu phạt trong danh sách thu phạt (FR-02-04).</summary>
public record FineDto(
    int Id,
    string ReaderCode,
    string ReaderName,
    FineType Type,
    decimal Amount,
    string? CopyId,
    string? BookTitle,
    string? Note,
    DateTime HandledAt,
    PaymentStatus PaymentStatus,
    DateTime? PaidAt);
