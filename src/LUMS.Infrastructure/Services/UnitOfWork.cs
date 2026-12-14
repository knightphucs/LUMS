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

    public async Task<T> ExecuteSerializableAsync<T>(Func<Task<T>> operation, CancellationToken ct = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var result = await operation();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception ex) when (ex is SqlException { Number: 1205 } or
                                      DbUpdateException { InnerException: SqlException { Number: 1205 } })
        {
            _db.ChangeTracker.Clear();
            throw new DomainException("Dữ liệu đang được cập nhật ở yêu cầu khác. Vui lòng tải lại và thử lại.");
        }
        catch
        {
            _db.ChangeTracker.Clear();
            throw;
        }
    }
}
