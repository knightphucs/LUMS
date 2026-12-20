using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Common;

/// <summary>Tạo tệp Excel cho các danh sách (lịch sử mượn, khoản quá hạn, nhật ký); cài đặt ở Infrastructure.</summary>
public interface IListExporter
{
    ExportFile ExportLoanHistory(IReadOnlyList<LoanHistoryItemDto> items, DateTime generatedAt);

    ExportFile ExportOverdueLoans(IReadOnlyList<LoanListItemDto> items, DateOnly today);

    ExportFile ExportSystemLog(IReadOnlyList<SystemLogDto> items, DateTime generatedAt);
}
