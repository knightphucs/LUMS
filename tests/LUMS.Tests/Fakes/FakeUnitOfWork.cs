using LUMS.Core.Interfaces.Common;

namespace LUMS.Tests.Fakes;

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    /// <summary>Đặt để mô phỏng SaveChanges lỗi (vd DB mất kết nối).</summary>
    public Exception? ThrowOnSave { get; set; }

    public Task<T> ExecuteSerializableAsync<T>(Func<Task<T>> operation, CancellationToken ct = default) => operation();

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        if (ThrowOnSave is not null)
        {
            throw ThrowOnSave;
        }

        SaveCount++;
        return Task.FromResult(1);
    }
}
