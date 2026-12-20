using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

/// <summary>Xuất dữ liệu ra tệp: lịch sử mượn (Độc giả), danh sách quá hạn (Thủ thư), nhật ký (Admin), lịch hạn trả (.ics).</summary>
public interface IExportService
{
    Task<ExportFile> ExportLoanHistoryAsync(int readerId, CancellationToken ct = default);

    Task<ExportFile> ExportOverdueLoansAsync(CancellationToken ct = default);

    Task<ExportFile> ExportSystemLogAsync(SystemLogCriteria criteria, CancellationToken ct = default);

    /// <summary>Lịch .ics các hạn trả của Độc giả; <paramref name="loanId"/> null = tất cả sách đang mượn.</summary>
    Task<ExportFile> ExportDueCalendarAsync(int readerId, int? loanId, CancellationToken ct = default);
}
