using LUMS.Core.Entities;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Tests.Fakes;

public sealed class FakeAccountRepository : IAccountRepository
{
    public Task<bool> ExistsByCodeAsync(string code, CancellationToken ct = default) =>
    Task.FromResult(Items.Any(a =>
        string.Equals(a.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default) =>
    Task.FromResult(Items.Any(a =>
        string.Equals(a.Email, email, StringComparison.OrdinalIgnoreCase)));
    
    public List<Account> Items { get; } = new();

    public Task<Account?> GetByLoginAsync(
        string emailOrCode,
        CancellationToken ct = default)
    {
        var account = Items.FirstOrDefault(a =>
            string.Equals(a.Email, emailOrCode, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.Code, emailOrCode, StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(account);
    }

    public Task<Account?> GetByIdAsync(
        object id,
        CancellationToken ct = default)
    {
        var account = Items.FirstOrDefault(a =>
            a.Id == Convert.ToInt32(id));

        return Task.FromResult(account);
    }

    public Task AddAsync(Account entity, CancellationToken ct = default)
    {
        if (entity.Id == 0)
        {
            entity.Id = Items.Count == 0
                ? 1
                : Items.Max(a => a.Id) + 1;
        }

        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(Account entity)
    {
        // Đối tượng được lưu trực tiếp trong Items nên không cần thao tác.
    }

    public void Remove(Account entity)
    {
        Items.Remove(entity);
    }

    public Task<int> CountAsync(CancellationToken ct = default)
    {
        return Task.FromResult(Items.Count);
    }

    public Task<IReadOnlyList<Account>> GetRecentAsync(
        int take,
        CancellationToken ct = default)
    {
        IReadOnlyList<Account> result = Items
            .OrderByDescending(a => a.CreatedAt)
            .Take(take)
            .ToList();

        return Task.FromResult(result);
    }
}