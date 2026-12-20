using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface IReportService
{
    /// <summary>Báo cáo trong khoảng ngày; để trống thì lấy 30 ngày gần nhất tính đến hôm nay.</summary>
    Task<ReportDto> GetAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);

    /// <summary>Báo cáo cùng khoảng ngày dưới dạng tệp Excel.</summary>
    Task<ExportFile> ExportAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
}
