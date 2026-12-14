namespace LUMS.Core.Interfaces.Common;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Giữ các lần đọc kiểm tra và ghi dữ liệu trong cùng giao dịch.</summary>
    Task<T> ExecuteSerializableAsync<T>(Func<Task<T>> operation, CancellationToken ct = default);
}
