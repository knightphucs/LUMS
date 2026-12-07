using LUMS.Core.Entities;

namespace LUMS.Core.Interfaces.Repositories;

public interface IFineRepository : IRepository<Fine>
{
    Task<decimal> SumCollectedAsync(DateTime from, DateTime to, CancellationToken ct = default);

    /// <summary>Tổng tiền phạt Độc giả còn nợ (PaymentStatus = ChuaThanhToan) — &gt; 0 thì không cho mượn (FR-02-01).</summary>
    Task<decimal> SumUnpaidByReaderAsync(int readerId, CancellationToken ct = default);
}
