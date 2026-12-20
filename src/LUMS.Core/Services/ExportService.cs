using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>Gom dữ liệu qua các service hiện có (mỗi trang tối đa theo giới hạn của chúng) rồi giao cho IListExporter.</summary>
public class ExportService : IExportService
{
    /// <summary>Trần số dòng mỗi tệp xuất, tránh một yêu cầu kéo cả bảng nhật ký lớn vào bộ nhớ.</summary>
    public const int MaxRows = 5000;

    private const int PageSize = 50; // = trần pageSize nhỏ nhất của các service nguồn (lịch sử mượn)

    private readonly ILoanService _loans;
    private readonly ISystemLogService _logs;
    private readonly IListExporter _exporter;
    private readonly IClock _clock;

    public ExportService(ILoanService loans, ISystemLogService logs, IListExporter exporter, IClock clock)
    {
        _loans = loans;
        _logs = logs;
        _exporter = exporter;
        _clock = clock;
    }

    public async Task<ExportFile> ExportLoanHistoryAsync(int readerId, CancellationToken ct = default)
    {
        var items = await CollectAsync(page => _loans.GetHistoryAsync(readerId, page, PageSize, ct), ct);
        return _exporter.ExportLoanHistory(items, _clock.Now);
    }

    public async Task<ExportFile> ExportOverdueLoansAsync(CancellationToken ct = default)
    {
        var items = await CollectAsync(
            page => _loans.SearchLoansAsync(
                new LoanListCriteria { Status = LoanListStatus.QuaHan, Page = page, PageSize = PageSize }, ct), ct);
        return _exporter.ExportOverdueLoans(items, _clock.Today);
    }

    public async Task<ExportFile> ExportSystemLogAsync(SystemLogCriteria criteria, CancellationToken ct = default)
    {
        var items = await CollectAsync(
            page => _logs.SearchAsync(new SystemLogCriteria
            {
                From = criteria.From, To = criteria.To, Keyword = criteria.Keyword, Page = page, PageSize = PageSize
            }, ct), ct);
        return _exporter.ExportSystemLog(items, _clock.Now);
    }

    public async Task<ExportFile> ExportDueCalendarAsync(int readerId, int? loanId, CancellationToken ct = default)
    {
        var loans = await _loans.GetActiveLoansAsync(readerId, ct);
        if (loanId is { } id)
        {
            loans = loans.Where(l => l.Id == id).ToList();
            if (loans.Count == 0)
            {
                throw new NotFoundException("Không tìm thấy khoản mượn đang mượn này.");
            }
        }

        if (loans.Count == 0)
        {
            throw new DomainException("Bạn chưa mượn cuốn sách nào nên chưa có hạn trả để thêm vào lịch.");
        }

        return DueCalendar.Build(loans, _clock.Now);
    }

    private static async Task<IReadOnlyList<T>> CollectAsync<T>(
        Func<int, Task<PagedResult<T>>> fetch, CancellationToken ct)
    {
        var all = new List<T>();
        for (var page = 1; all.Count < MaxRows; page++)
        {
            ct.ThrowIfCancellationRequested();
            var result = await fetch(page);
            all.AddRange(result.Items);
            if (page >= result.TotalPages || result.Items.Count == 0)
            {
                break;
            }
        }

        return all.Count > MaxRows ? all.Take(MaxRows).ToList() : all;
    }
}
