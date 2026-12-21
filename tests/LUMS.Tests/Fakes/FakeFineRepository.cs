using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Tests.Fakes;

public sealed class FakeFineRepository : IFineRepository
{
    public List<Fine> Items { get; } = new();

    public Task<decimal> SumCollectedAsync(DateTime from, DateTime to, CancellationToken ct = default) =>
        Task.FromResult(Items
            .Where(f => f.PaymentStatus == PaymentStatus.DaThanhToan
                        && (f.PaidAt ?? f.HandledAt) >= from && (f.PaidAt ?? f.HandledAt) < to)
            .Sum(f => f.Amount));

    public Task<decimal> SumIssuedAsync(DateTime from, DateTime to, CancellationToken ct = default) =>
        Task.FromResult(Items.Where(f => f.HandledAt >= from && f.HandledAt < to).Sum(f => f.Amount));

    public Task<IReadOnlyList<LUMS.Core.Dtos.MonthlyAmount>> GetCollectedPerMonthAsync(
        DateTime from, DateTime to, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LUMS.Core.Dtos.MonthlyAmount>>(Items
            .Where(f => f.PaymentStatus == PaymentStatus.DaThanhToan
                        && (f.PaidAt ?? f.HandledAt) >= from && (f.PaidAt ?? f.HandledAt) < to)
            .GroupBy(f => new { (f.PaidAt ?? f.HandledAt).Year, (f.PaidAt ?? f.HandledAt).Month })
            .Select(g => new LUMS.Core.Dtos.MonthlyAmount(g.Key.Year, g.Key.Month, g.Sum(f => f.Amount)))
            .ToList());

    public Task<decimal> SumUnpaidByReaderAsync(int readerId, CancellationToken ct = default) =>
        Task.FromResult(Items
            .Where(f => f.ReaderId == readerId && f.PaymentStatus == PaymentStatus.ChuaThanhToan)
            .Sum(f => f.Amount));

    public Task<IReadOnlyList<Fine>> SearchAsync(
        string? readerCode, bool unpaidOnly, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Fine>>(Items
            .Where(f => string.IsNullOrWhiteSpace(readerCode)
                        || f.Reader?.Code == readerCode.Trim() || f.Reader?.Email == readerCode.Trim())
            .Where(f => !unpaidOnly || f.PaymentStatus == PaymentStatus.ChuaThanhToan)
            .OrderByDescending(f => f.HandledAt)
            .ThenByDescending(f => f.Id)
            .Take(take)
            .ToList());

    public Task<IReadOnlyList<Fine>> GetByLoanAsync(int loanId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Fine>>(
            Items.Where(f => f.LoanId == loanId).OrderByDescending(f => f.HandledAt).ToList());

    public Task<Fine?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(f => f.Id == id));

    public Task<Fine?> GetForUpdateAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(f => f.Id == id));

    public Task<Fine?> GetByIdAsync(object id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(f => f.Id.Equals(id)));

    public Task AddAsync(Fine entity, CancellationToken ct = default)
    {
        if (entity.Id == 0)
        {
            entity.Id = Items.Count == 0 ? 1 : Items.Max(f => f.Id) + 1;
        }

        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(Fine entity)
    {
    }

    public void Remove(Fine entity) => Items.Remove(entity);
}
