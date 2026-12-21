using LUMS.Core.Dtos;
using LUMS.Core.Entities;

namespace LUMS.Core.Interfaces.Repositories;

public interface IFineRepository : IRepository<Fine>
{
    Task<decimal> SumCollectedAsync(DateTime from, DateTime to, CancellationToken ct = default);

    /// <summary>Tổng tiền phiếu phạt lập trong [from, to) (theo ngày xử lý), bất kể đã thanh toán hay chưa.</summary>
    Task<decimal> SumIssuedAsync(DateTime from, DateTime to, CancellationToken ct = default);

    /// <summary>Tiền phạt đã thu theo tháng trong [from, to) (theo ngày thu tiền).</summary>
    Task<IReadOnlyList<MonthlyAmount>> GetCollectedPerMonthAsync(DateTime from, DateTime to, CancellationToken ct = default);

    /// <summary>Tổng tiền phạt Độc giả còn nợ (PaymentStatus = ChuaThanhToan) — &gt; 0 thì không cho mượn (FR-02-01).</summary>
    Task<decimal> SumUnpaidByReaderAsync(int readerId, CancellationToken ct = default);

    /// <summary>
    /// Phiếu phạt kèm Độc giả và bản sao → đầu sách (không tracking), mới nhất trước. readerCode khớp mã thẻ hoặc email;
    /// null = mọi Độc giả. Tối đa <paramref name="take"/> phiếu (FR-02-04).
    /// </summary>
    Task<IReadOnlyList<Fine>> SearchAsync(string? readerCode, bool unpaidOnly, int take, CancellationToken ct = default);

    /// <summary>Các phiếu phạt lập cho một khoản mượn, mới nhất trước; không tracking.</summary>
    Task<IReadOnlyList<Fine>> GetByLoanAsync(int loanId, CancellationToken ct = default);

    Task<Fine?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default);

    /// <summary>Phiếu phạt theo Id kèm Độc giả, CÓ tracking (để đánh dấu đã thu tiền — FR-02-04).</summary>
    Task<Fine?> GetForUpdateAsync(int id, CancellationToken ct = default);
}
