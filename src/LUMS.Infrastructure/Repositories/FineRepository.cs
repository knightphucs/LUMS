using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LUMS.Infrastructure.Repositories;

public class FineRepository : EfRepository<Fine>, IFineRepository
{
    public FineRepository(LumsDbContext db) : base(db)
    {
    }

    public async Task<decimal> SumCollectedAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        var total = await Db.Fines.AsNoTracking()
            // Tính theo ngày thu tiền (FR-02-04); phiếu cũ chưa có NgayThanhToan thì lấy ngày xử lý.
            .Where(f => f.PaymentStatus == PaymentStatus.DaThanhToan
                        && (f.PaidAt ?? f.HandledAt) >= from && (f.PaidAt ?? f.HandledAt) < to)
            .SumAsync(f => (decimal?)f.Amount, ct);
        return total ?? 0m;
    }

    public async Task<decimal> SumIssuedAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        var total = await Db.Fines.AsNoTracking()
            .Where(f => f.HandledAt >= from && f.HandledAt < to)
            .SumAsync(f => (decimal?)f.Amount, ct);
        return total ?? 0m;
    }

    public async Task<IReadOnlyList<MonthlyAmount>> GetCollectedPerMonthAsync(
        DateTime from, DateTime to, CancellationToken ct = default)
    {
        var rows = await Db.Fines.AsNoTracking()
            .Where(f => f.PaymentStatus == PaymentStatus.DaThanhToan
                        && (f.PaidAt ?? f.HandledAt) >= from && (f.PaidAt ?? f.HandledAt) < to)
            .Select(f => new { Date = f.PaidAt ?? f.HandledAt, f.Amount })
            .ToListAsync(ct);
        return rows
            .GroupBy(r => new { r.Date.Year, r.Date.Month })
            .Select(g => new MonthlyAmount(g.Key.Year, g.Key.Month, g.Sum(r => r.Amount)))
            .ToList();
    }

    public async Task<decimal> SumUnpaidByReaderAsync(int readerId, CancellationToken ct = default)
    {
        var total = await Db.Fines.AsNoTracking()
            .Where(f => f.ReaderId == readerId && f.PaymentStatus == PaymentStatus.ChuaThanhToan)
            .SumAsync(f => (decimal?)f.Amount, ct);
        return total ?? 0m;
    }

    public async Task<IReadOnlyList<Fine>> SearchAsync(
        string? readerCode, bool unpaidOnly, int take, CancellationToken ct = default)
    {
        var query = Db.Fines.AsNoTracking()
            .Include(f => f.Reader)
            .Include(f => f.Copy).ThenInclude(c => c!.BookTitle)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(readerCode))
        {
            var code = readerCode.Trim();
            query = query.Where(f => f.Reader.Code == code || f.Reader.Email == code);
        }

        if (unpaidOnly)
        {
            query = query.Where(f => f.PaymentStatus == PaymentStatus.ChuaThanhToan);
        }

        return await query
            .OrderByDescending(f => f.HandledAt)
            .ThenByDescending(f => f.Id)
            .Take(take)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Fine>> GetByLoanAsync(int loanId, CancellationToken ct = default) =>
        await Db.Fines.AsNoTracking()
            .Where(f => f.LoanId == loanId)
            .OrderByDescending(f => f.HandledAt).ThenByDescending(f => f.Id)
            .ToListAsync(ct);

    public Task<Fine?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default) =>
        Db.Fines.AsNoTracking()
            .Include(f => f.Reader)
            .Include(f => f.Copy).ThenInclude(c => c!.BookTitle)
            .FirstOrDefaultAsync(f => f.Id == id, ct);

    public Task<Fine?> GetForUpdateAsync(int id, CancellationToken ct = default) =>
        Db.Fines
            .Include(f => f.Reader)
            .FirstOrDefaultAsync(f => f.Id == id, ct);
}
