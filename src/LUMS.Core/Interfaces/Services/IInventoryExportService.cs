using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface IInventoryExportService
{
    /// <summary>
    /// Xuất danh sách kiểm kê kho sách theo đúng bộ lọc đang áp dụng (bỏ qua phân trang) — FR-02-05.
    /// Không có đầu sách nào phù hợp → DomainException ("không có gì để xuất").
    /// </summary>
    Task<ExportFile> ExportBooksAsync(BookSearchCriteria filter, CancellationToken ct = default);
}
