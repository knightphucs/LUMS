using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Common;

/// <summary>Tạo tệp Excel báo cáo hoạt động; cài đặt ở Infrastructure để Core không phụ thuộc thư viện bảng tính.</summary>
public interface IReportExporter
{
    ExportFile Export(ReportDto report);
}
