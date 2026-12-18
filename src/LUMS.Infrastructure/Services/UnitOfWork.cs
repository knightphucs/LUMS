using System.Data;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LUMS.Infrastructure.Services;

public class UnitOfWork : IUnitOfWork
{
    private readonly LumsDbContext _db;

    public UnitOfWork(LumsDbContext db)
    {
        _db = db;
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);

    // NFR-04: transaction tự mở phải chạy trong execution strategy (EnableRetryOnFailure),
    // để khi lỗi tạm thời (mất kết nối, deadlock 1205, ...) cả khối được chạy lại từ đầu.
    public async Task<T> ExecuteSerializableAsync<T>(Func<Task<T>> operation, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                try
                {
                    var result = await operation();
                    await transaction.CommitAsync(ct);
                    return result;
                }
                catch
                {
                    // Bỏ thay đổi dở dang để lần thử lại (hoặc yêu cầu sau) đọc dữ liệu mới.
                    _db.ChangeTracker.Clear();
                    throw;
                }
            });
        }
        catch (Exception ex) when (IsDeadlock(ex))
        {
            throw new DomainException("Dữ liệu đang được cập nhật ở yêu cầu khác. Vui lòng tải lại và thử lại.");
        }
    }

    // Deadlock còn lại sau khi hết lượt thử: lỗi gốc nằm trong RetryLimitExceededException hoặc DbUpdateException.
    private static bool IsDeadlock(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is SqlException { Number: 1205 })
                return true;
        }

        return false;
    }
}
