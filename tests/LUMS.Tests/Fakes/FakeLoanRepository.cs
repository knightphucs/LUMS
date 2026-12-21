using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Tests.Fakes;

public sealed class FakeLoanRepository : ILoanRepository
{
    public List<Loan> Items { get; } = new();

    public Task<IReadOnlyList<Loan>> GetOpenDueByAsync(DateOnly dueOnOrBefore, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Loan>>(Items
            .Where(l => l.ReturnedDate is null && l.Status != Core.Enums.LoanStatus.DaTra && l.DueDate <= dueOnOrBefore
                        && l.Reader.Status == Core.Enums.AccountStatus.HoatDong)
            .OrderBy(l => l.DueDate).ThenBy(l => l.Id).ToList());

    public Task<IReadOnlyList<Loan>> GetOverdueOpenAsync(DateOnly today, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Loan>>(Items
            .Where(l => l.ReturnedDate is null && l.Status != Core.Enums.LoanStatus.DaTra && l.DueDate < today)
            .OrderBy(l => l.DueDate).ThenBy(l => l.Id).Take(take).ToList());

    public Task<int> CountBorrowedBetweenAsync(DateTime from, DateTime toExclusive, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(l => l.BorrowedAt >= from && l.BorrowedAt < toExclusive));

    public Task<int> CountReturnedBetweenAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(l => l.ReturnedDate is { } d && d >= from && d <= to));

    public Task<IReadOnlyList<BookBorrowCount>> GetTopBorrowedAsync(
        DateTime from, DateTime toExclusive, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BookBorrowCount>>(Items
            .Where(l => l.BorrowedAt >= from && l.BorrowedAt < toExclusive)
            .GroupBy(l => l.Copy.BookTitle)
            .Select(g => new BookBorrowCount(g.Key.Id, g.Key.Title, g.Key.Author, g.Count()))
            .OrderByDescending(b => b.Count).ThenBy(b => b.BookTitleId)
            .Take(take).ToList());

    public Task<Loan?> GetByIdAsync(object id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(l => l.Id.Equals(id)));

    public Task<Loan?> GetByIdWithCopyAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(l => l.Id == id));

    public Task<Loan?> GetDetailAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(l => l.Id == id));

    public Task<IReadOnlyList<Loan>> GetActiveByReaderAsync(int readerId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Loan>>(
            Items.Where(l => l.ReaderId == readerId && l.ReturnedDate is null).ToList());

    public Task<int> CountActiveAsync(CancellationToken ct = default) =>
        Task.FromResult(Items.Count(l => l.ReturnedDate is null));

    public Task<int> CountActiveByReaderAsync(int readerId, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(l => l.ReaderId == readerId && l.ReturnedDate is null));

    public Task<IReadOnlyList<Loan>> GetOpenByBookAsync(int bookTitleId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Loan>>(
            Items.Where(l => l.Copy?.BookTitleId == bookTitleId && l.ReturnedDate is null).ToList());

    public Task<Loan?> GetOpenByCopyAsync(string copyId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(l => l.CopyId == copyId && l.ReturnedDate is null));

    public Task<int> CountTransactionsOnAsync(DateOnly day, CancellationToken ct = default) =>
        Task.FromResult(
            Items.Count(l => DateOnly.FromDateTime(l.BorrowedAt) == day) +
            Items.Count(l => l.ReturnedDate == day));

    public Task<int> CountOverdueAsync(DateOnly today, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(l => l.ReturnedDate is null && l.DueDate < today));

    public Task<IReadOnlyList<MonthlyLoanCount>> CountBorrowedPerMonthAsync(DateTime from, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MonthlyLoanCount>>(
            Items.Where(l => l.BorrowedAt >= from)
                 .GroupBy(l => new { l.BorrowedAt.Year, l.BorrowedAt.Month })
                 .Select(g => new MonthlyLoanCount(g.Key.Year, g.Key.Month, g.Count()))
                 .ToList());

    public Task<PagedResult<Loan>> SearchAsync(
        LoanListStatus status, string? keyword, int? year, int? month, DateOnly today,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = Items.AsEnumerable();
        query = status switch
        {
            LoanListStatus.DangMuon => query.Where(l => l.ReturnedDate is null),
            LoanListStatus.QuaHan => query.Where(l => l.ReturnedDate is null && l.DueDate < today),
            LoanListStatus.DaTra => query.Where(l => l.ReturnedDate is not null),
            _ => query
        };
        if (year is { } y) query = query.Where(l => l.BorrowedAt.Year == y);
        if (month is { } m) query = query.Where(l => l.BorrowedAt.Month == m);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(l =>
                l.CopyId.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                l.Copy.BookTitle.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                l.Reader.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                l.Reader.Code.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        return Task.FromResult(ToPage(query, page, pageSize));
    }

    public Task<PagedResult<Loan>> GetByReaderAsync(int readerId, int page, int pageSize, CancellationToken ct = default) =>
        Task.FromResult(ToPage(Items.Where(l => l.ReaderId == readerId), page, pageSize));

    private static PagedResult<Loan> ToPage(IEnumerable<Loan> query, int page, int pageSize)
    {
        var matches = query.OrderByDescending(l => l.BorrowedAt).ThenByDescending(l => l.Id).ToList();
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(matches.Count / (double)pageSize)));
        return new PagedResult<Loan>(matches.Skip((page - 1) * pageSize).Take(pageSize).ToList(), matches.Count, page, pageSize);
    }

    public Task AddAsync(Loan entity, CancellationToken ct = default)
    {
        // Mô phỏng cột identity: tự cấp Id tăng dần nếu chưa có.
        if (entity.Id == 0)
        {
            entity.Id = Items.Count == 0 ? 1 : Items.Max(l => l.Id) + 1;
        }

        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(Loan entity)
    {
    }

    public void Remove(Loan entity) => Items.Remove(entity);
}
