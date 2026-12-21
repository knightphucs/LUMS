using LUMS.Core.Dtos;
using LUMS.Core.Entities;

namespace LUMS.Core.Interfaces.Repositories;

public interface ILoanRepository : IRepository<Loan>
{
    Task<Loan?> GetByIdWithCopyAsync(int id, CancellationToken ct = default);

    /// <summary>Khoản mượn kèm Copy → BookTitle, Reader và Librarian; không tracking. Null nếu không có.</summary>
    Task<Loan?> GetDetailAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<Loan>> GetActiveByReaderAsync(int readerId, CancellationToken ct = default);

    Task<int> CountActiveAsync(CancellationToken ct = default);

    /// <summary>Số sách Độc giả đang giữ (khoản mượn chưa trả, kể cả quá hạn) — so với MaxBooksPerReader (FR-02-01).</summary>
    Task<int> CountActiveByReaderAsync(int readerId, CancellationToken ct = default);

    /// <summary>
    /// Khoản mượn đang mở (chưa trả) của một bản sao, kèm Copy → BookTitle và Reader; CÓ tracking để sửa rồi SaveChanges
    /// (FR-02-02 trả sách). Null nếu bản sao không có ai đang mượn.
    /// </summary>
    /// <summary>Các khoản mượn chưa trả của mọi bản sao thuộc một đầu sách, kèm Độc giả.</summary>
    Task<IReadOnlyList<Loan>> GetOpenByBookAsync(int bookTitleId, CancellationToken ct = default);

    Task<Loan?> GetOpenByCopyAsync(string copyId, CancellationToken ct = default);

    /// <summary>Số giao dịch trong ngày: khoản mượn tạo trong ngày + khoản mượn được trả trong ngày.</summary>
    Task<int> CountTransactionsOnAsync(DateOnly day, CancellationToken ct = default);

    Task<int> CountOverdueAsync(DateOnly today, CancellationToken ct = default);

    Task<IReadOnlyList<MonthlyLoanCount>> CountBorrowedPerMonthAsync(DateTime from, CancellationToken ct = default);

    /// <summary>
    /// Danh sách khoản mượn cho Thủ thư/Admin (không tracking, kèm Copy → BookTitle và Reader), mới nhất trước.
    /// Trạng thái "quá hạn" tính theo <paramref name="today"/> (khớp CountOverdueAsync). Trang vượt quá thì lấy trang cuối.
    /// </summary>
    Task<PagedResult<Loan>> SearchAsync(
        LoanListStatus status, string? keyword, int? year, int? month, DateOnly today,
        int page, int pageSize, CancellationToken ct = default);

    /// <summary>Khoản mượn chưa trả có hạn trả &lt;= <paramref name="dueOnOrBefore"/> của Độc giả đang hoạt động, kèm Reader và Copy → BookTitle; không tracking.</summary>
    Task<IReadOnlyList<Loan>> GetOpenDueByAsync(DateOnly dueOnOrBefore, CancellationToken ct = default);

    /// <summary>Khoản mượn chưa trả đã quá hạn (hạn &lt; <paramref name="today"/>), kèm Reader; quá hạn lâu nhất trước, tối đa <paramref name="take"/>.</summary>
    Task<IReadOnlyList<Loan>> GetOverdueOpenAsync(DateOnly today, int take, CancellationToken ct = default);

    Task<int> CountBorrowedBetweenAsync(DateTime from, DateTime toExclusive, CancellationToken ct = default);

    Task<int> CountReturnedBetweenAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

    /// <summary>Đầu sách được mượn nhiều nhất trong [from, toExclusive), nhiều lượt nhất trước.</summary>
    Task<IReadOnlyList<BookBorrowCount>> GetTopBorrowedAsync(
        DateTime from, DateTime toExclusive, int take, CancellationToken ct = default);

    /// <summary>Mọi khoản mượn của một Độc giả (kể cả đã trả), mới nhất trước, kèm Copy → BookTitle; không tracking.</summary>
    Task<PagedResult<Loan>> GetByReaderAsync(int readerId, int page, int pageSize, CancellationToken ct = default);
}
