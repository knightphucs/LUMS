using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Common;

/// <summary>Tạo tệp Excel kiểm kê kho sách (FR-02-05). Cài đặt nằm ở Infrastructure để Core không phụ thuộc thư viện bảng tính.</summary>
public interface IBookInventoryExporter
{
    ExportFile Export(IReadOnlyList<BookSummaryDto> books, DateTime generatedAt);
}
