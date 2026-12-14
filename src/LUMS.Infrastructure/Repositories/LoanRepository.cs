using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LUMS.Infrastructure.Repositories;

public class LoanRepository : EfRepository<Loan>, ILoanRepository
{
    public LoanRepository(LumsDbContext db) : base(db)
    {
    }

    public Task<Loan?> GetByIdWithCopyAsync(int id, CancellationToken ct = default) =>
        Db.Loans.Include(l => l.Copy).FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<IReadOnlyList<Loan>> GetActiveByReaderAsync(int readerId, CancellationToken ct = default) =>
        await Db.Loans.AsNoTracking()
            .Include(l => l.Copy).ThenInclude(c => c.BookTitle)
            .Where(l => l.ReaderId == readerId && l.Status != LoanStatus.DaTra)
            .OrderBy(l => l.DueDate).ThenBy(l => l.Id)
            .ToListAsync(ct);

    public Task<int> CountActiveAsync(CancellationToken ct = default) =>
        Db.Loans.CountAsync(l => l.Status != LoanStatus.DaTra, ct);

    public Task<int> CountActiveByReaderAsync(int readerId, CancellationToken ct = default) =>
        Db.Loans.CountAsync(l => l.ReaderId == readerId && l.Status != LoanStatus.DaTra, ct);

    public Task<Loan?> GetOpenByCopyAsync(string copyId, CancellationToken ct = default) =>
        Db.Loans
            .Include(l => l.Copy).ThenInclude(c => c.BookTitle)
            .Include(l => l.Reader)
            .FirstOrDefaultAsync(l => l.CopyId == copyId && l.Status != LoanStatus.DaTra, ct);

    public async Task<int> CountTransactionsOnAsync(DateOnly day, CancellationToken ct = default)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);
        var borrowed = await Db.Loans.CountAsync(l => l.BorrowedAt >= start && l.BorrowedAt < end, ct);
        var returned = await Db.Loans.CountAsync(l => l.ReturnedDate == day, ct);
        return borrowed + returned;
    }

    public Task<int> CountOverdueAsync(DateOnly today, CancellationToken ct = default) =>
        Db.Loans.CountAsync(
            l => l.Status == LoanStatus.QuaHan || (l.Status == LoanStatus.DangMuon && l.DueDate < today), ct);

    public async Task<IReadOnlyList<MonthlyLoanCount>> CountBorrowedPerMonthAsync(DateTime from, CancellationToken ct = default) =>
        await Db.Loans.AsNoTracking()
            .Where(l => l.BorrowedAt >= from)
            .GroupBy(l => new { l.BorrowedAt.Year, l.BorrowedAt.Month })
            .Select(g => new MonthlyLoanCount(g.Key.Year, g.Key.Month, g.Count()))
            .ToListAsync(ct);

    public async Task<PagedResult<Loan>> SearchAsync(
        LoanListStatus status, string? keyword, int? year, int? month, DateOnly today,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = Db.Loans.AsNoTracking().AsQueryable();

        query = status switch
        {
            LoanListStatus.DangMuon => query.Where(l => l.Status != LoanStatus.DaTra),
            LoanListStatus.QuaHan => query.Where(
                l => l.Status == LoanStatus.QuaHan || (l.Status == LoanStatus.DangMuon && l.DueDate < today)),
            LoanListStatus.DaTra => query.Where(l => l.Status == LoanStatus.DaTra),
            _ => query
        };

        if (year is { } borrowedYear)
            query = query.Where(l => l.BorrowedAt.Year == borrowedYear);
        if (month is { } borrowedMonth)
            query = query.Where(l => l.BorrowedAt.Month == borrowedMonth);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var text = keyword.Trim();
            query = query.Where(l =>
                l.CopyId.Contains(text) ||
                l.Copy.BookTitle.Title.Contains(text) ||
                l.Reader.FullName.Contains(text) ||
                l.Reader.Code.Contains(text));
        }

        return await ToPageAsync(query, page, pageSize, ct);
    }

    public Task<PagedResult<Loan>> GetByReaderAsync(
        int readerId, int page, int pageSize, CancellationToken ct = default) =>
        ToPageAsync(Db.Loans.AsNoTracking().Where(l => l.ReaderId == readerId), page, pageSize, ct);

    /// <summary>Đếm, đưa trang về trang cuối nếu vượt quá, nạp kèm sách + Độc giả, mới nhất trước.</summary>
    private static async Task<PagedResult<Loan>> ToPageAsync(
        IQueryable<Loan> query, int page, int pageSize, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var items = await query
            .Include(l => l.Copy).ThenInclude(c => c.BookTitle)
            .Include(l => l.Reader)
            .OrderByDescending(l => l.BorrowedAt).ThenByDescending(l => l.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<Loan>(items, total, page, pageSize);
    }
}
