using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

/// <summary>Bộ lọc trạng thái của danh sách khoản mượn (Thủ thư / Admin).</summary>
public enum LoanListStatus
{
    /// <summary>Mọi khoản mượn.</summary>
    TatCa,

    /// <summary>Chưa trả (kể cả quá hạn) — khớp thẻ "Tổng sách đang mượn" ở Dashboard.</summary>
    DangMuon,

    /// <summary>Chưa trả và đã quá hạn — khớp thẻ "Sách quá hạn chưa trả" ở Dashboard.</summary>
    QuaHan,

    /// <summary>Đã trả.</summary>
    DaTra
}

/// <summary>Tiêu chí tìm danh sách khoản mượn: lọc theo trạng thái, từ khóa, tháng mượn.</summary>
public class LoanListCriteria
{
    public LoanListStatus Status { get; set; } = LoanListStatus.TatCa;

    /// <summary>Khớp mã bản sao, tên sách, họ tên hoặc mã thẻ của Độc giả.</summary>
    public string? Keyword { get; set; }

    public int? Year { get; set; }
    public int? Month { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 15;
}

/// <summary>Một dòng trong danh sách khoản mượn của Thủ thư. <see cref="OverdueDays"/> &gt; 0 = đang quá hạn.</summary>
public record LoanListItemDto(
    int Id,
    string CopyId,
    string BookTitle,
    string ReaderName,
    string ReaderCode,
    DateTime BorrowedAt,
    DateOnly DueDate,
    DateOnly? ReturnedDate,
    int OverdueDays,
    LoanStatus Status);

/// <summary>Thông tin đầy đủ của một khoản mượn (trang chi tiết cho Thủ thư / Admin).</summary>
public record LoanDetailDto(
    int Id,
    string CopyId,
    int BookTitleId,
    string BookTitle,
    string Author,
    string Isbn,
    string? CoverImage,
    int ReaderId,
    string ReaderName,
    string ReaderCode,
    string ReaderEmail,
    string? LibrarianName,
    DateTime BorrowedAt,
    DateOnly DueDate,
    DateOnly? ReturnedDate,
    int RenewalCount,
    int OverdueDays,
    decimal EstimatedFine,
    LoanStatus Status,
    IReadOnlyList<LoanFineDto> Fines);

/// <summary>Phiếu phạt đã lập cho một khoản mượn, hiện ở trang chi tiết khoản mượn.</summary>
public record LoanFineDto(
    int Id, FineType Type, decimal Amount, PaymentStatus PaymentStatus, DateTime HandledAt, DateTime? PaidAt, string? Note);

/// <summary>Một dòng trong lịch sử mượn của Độc giả (cả sách đã trả).</summary>
public record LoanHistoryItemDto(
    int Id,
    string CopyId,
    int BookTitleId,
    string BookTitle,
    string? CoverImage,
    DateTime BorrowedAt,
    DateOnly DueDate,
    DateOnly? ReturnedDate,
    int OverdueDays,
    LoanStatus Status);
