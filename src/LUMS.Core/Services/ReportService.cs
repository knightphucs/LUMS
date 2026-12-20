using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>Báo cáo hoạt động thư viện cho Admin (mượn/trả, phạt, sách mượn nhiều, độc giả quá hạn).</summary>
public class ReportService : IReportService
{
    public const int DefaultDays = 30;
    public const int MaxDays = 366;
    public const int TopCount = 10;
    private const int OverdueScanLimit = 1000;

    private readonly ILoanRepository _loans;
    private readonly IFineRepository _fines;
    private readonly IPolicyRepository _policies;
    private readonly IReportExporter _exporter;
    private readonly IClock _clock;

    public ReportService(
        ILoanRepository loans, IFineRepository fines, IPolicyRepository policies, IReportExporter exporter, IClock clock)
    {
        _loans = loans;
        _fines = fines;
        _policies = policies;
        _exporter = exporter;
        _clock = clock;
    }

    public async Task<ReportDto> GetAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var today = _clock.Today;
        var end = to ?? today;
        var start = from ?? end.AddDays(-(DefaultDays - 1));
        if (start > end)
        {
            throw new DomainException("Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        }

        if (end.DayNumber - start.DayNumber + 1 > MaxDays)
        {
            throw new DomainException($"Khoảng báo cáo tối đa {MaxDays} ngày.");
        }

        var fromTime = start.ToDateTime(TimeOnly.MinValue);
        var toTime = end.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;

        var summary = new ReportSummaryDto(
            await _loans.CountBorrowedBetweenAsync(fromTime, toTime, ct),
            await _loans.CountReturnedBetweenAsync(start, end, ct),
            await _fines.SumIssuedAsync(fromTime, toTime, ct),
            await _fines.SumCollectedAsync(fromTime, toTime, ct),
            await _loans.CountOverdueAsync(today, ct));

        var topBooks = await _loans.GetTopBorrowedAsync(fromTime, toTime, TopCount, ct);

        var overdueReaders = (await _loans.GetOverdueOpenAsync(today, OverdueScanLimit, ct))
            .GroupBy(l => l.ReaderId)
            .Select(g => new OverdueReaderDto(
                g.First().Reader.Code,
                g.First().Reader.FullName,
                g.Count(),
                g.Max(l => l.GetOverdueDays(today)),
                g.Sum(l => l.GetOverdueDays(today)) * policy.FinePerDay))
            .OrderByDescending(r => r.AccruedFine)
            .ThenBy(r => r.ReaderCode, StringComparer.Ordinal)
            .Take(TopCount)
            .ToList();

        var firstMonth = new DateTime(start.Year, start.Month, 1);
        var borrowedByMonth = await _loans.CountBorrowedPerMonthAsync(firstMonth, ct);
        var finesByMonth = await _fines.GetCollectedPerMonthAsync(firstMonth, toTime, ct);
        var months = new List<MonthlyReportRow>();
        for (var m = firstMonth; m < toTime; m = m.AddMonths(1))
        {
            months.Add(new MonthlyReportRow(
                m.Year, m.Month,
                borrowedByMonth.FirstOrDefault(r => r.Year == m.Year && r.Month == m.Month)?.Count ?? 0,
                finesByMonth.FirstOrDefault(r => r.Year == m.Year && r.Month == m.Month)?.Amount ?? 0m));
        }

        return new ReportDto(start, end, _clock.Now, summary, topBooks, overdueReaders, months);
    }

    public async Task<ExportFile> ExportAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default) =>
        _exporter.Export(await GetAsync(from, to, ct));
}
