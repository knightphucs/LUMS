using LUMS.Core.Dtos;
using LUMS.Core.Entities;

namespace LUMS.Core.Interfaces.Repositories;

public interface ILoanRepository : IRepository<Loan>
{
    Task<Loan?> GetByIdWithCopyAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<Loan>> GetActiveByReaderAsync(int readerId, CancellationToken ct = default);

    Task<int> CountActiveAsync(CancellationToken ct = default);

    /// <summary>Số sách Độc giả đang giữ (khoản mượn chưa trả, kể cả quá hạn) — so với MaxBooksPerReader (FR-02-01).</summary>
    Task<int> CountActiveByReaderAsync(int readerId, CancellationToken ct = default);

    /// <summary>
    /// Khoản mượn đang mở (chưa trả) của một bản sao, kèm Copy → BookTitle và Reader; CÓ tracking để sửa rồi SaveChanges
    /// (FR-02-02 trả sách). Null nếu bản sao không có ai đang mượn.
    /// </summary>
    Task<Loan?> GetOpenByCopyAsync(string copyId, CancellationToken ct = default);

    /// <summary>Số giao dịch trong ngày: khoản mượn tạo trong ngày + khoản mượn được trả trong ngày.</summary>
    Task<int> CountTransactionsOnAsync(DateOnly day, CancellationToken ct = default);

    Task<int> CountOverdueAsync(DateOnly today, CancellationToken ct = default);

    Task<IReadOnlyList<MonthlyLoanCount>> CountBorrowedPerMonthAsync(DateTime from, CancellationToken ct = default);
}
