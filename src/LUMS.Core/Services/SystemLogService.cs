using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>Xem nhật ký hệ thống (FR-03-04).</summary>
public class SystemLogService : ISystemLogService
{
    private readonly ISystemLogRepository _logs;

    public SystemLogService(ISystemLogRepository logs)
    {
        _logs = logs;
    }

    public async Task<PagedResult<SystemLogDto>> SearchAsync(SystemLogCriteria criteria, CancellationToken ct = default)
    {
        if (criteria.From is { } from && criteria.To is { } to && from > to)
        {
            throw new DomainException("Ngày bắt đầu không được sau ngày kết thúc.");
        }

        var result = await _logs.SearchAsync(
            criteria.From?.ToDateTime(TimeOnly.MinValue),
            criteria.To?.AddDays(1).ToDateTime(TimeOnly.MinValue),
            criteria.Keyword?.Trim(),
            Math.Max(1, criteria.Page),
            Math.Clamp(criteria.PageSize, 1, 100),
            criteria.AccountId,
            ct);

        var items = result.Items
            .Select(l => new SystemLogDto(l.Timestamp, l.Account.FullName, l.Account.Role, l.Action))
            .ToList();
        return new PagedResult<SystemLogDto>(items, result.TotalCount, result.Page, result.PageSize);
    }
}
