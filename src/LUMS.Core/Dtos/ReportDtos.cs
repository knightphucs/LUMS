namespace LUMS.Core.Dtos;

/// <summary>Đầu sách và số lượt mượn trong một khoảng thời gian.</summary>
public record BookBorrowCount(int BookTitleId, string Title, string Author, int Count);

/// <summary>Tiền phạt thu được trong một tháng.</summary>
public record MonthlyAmount(int Year, int Month, decimal Amount);

public record ReportSummaryDto(
    int Borrowed,
    int Returned,
    decimal FinesIssued,
    decimal FinesCollected,
    int OverdueNow);

/// <summary>Độc giả đang giữ sách quá hạn: số khoản, số ngày trễ lớn nhất và tiền phạt tạm tính.</summary>
public record OverdueReaderDto(
    string ReaderCode, string ReaderName, int OverdueLoans, int MaxOverdueDays, decimal AccruedFine);

public record MonthlyReportRow(int Year, int Month, int Borrowed, decimal FinesCollected);

/// <summary>Báo cáo hoạt động thư viện cho Admin trong khoảng ngày [From, To] (gồm cả hai đầu).</summary>
public record ReportDto(
    DateOnly From,
    DateOnly To,
    DateTime GeneratedAt,
    ReportSummaryDto Summary,
    IReadOnlyList<BookBorrowCount> TopBooks,
    IReadOnlyList<OverdueReaderDto> OverdueReaders,
    IReadOnlyList<MonthlyReportRow> Months);
