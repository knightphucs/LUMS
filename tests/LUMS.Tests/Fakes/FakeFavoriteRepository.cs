using LUMS.Core.Entities;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Tests.Fakes;

public sealed class FakeFavoriteRepository : IFavoriteRepository
{
    public List<FavoriteBook> Items { get; } = new();

    public Task<FavoriteBook?> GetByIdAsync(object id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(f => f.Id.Equals(id)));

    public Task AddAsync(FavoriteBook entity, CancellationToken ct = default)
    {
        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(FavoriteBook entity)
    {
    }

    public void Remove(FavoriteBook entity) => Items.Remove(entity);

    public Task<FavoriteBook?> GetAsync(int readerId, int bookTitleId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(f => f.ReaderId == readerId && f.BookTitleId == bookTitleId));

    public Task<bool> ExistsAsync(int readerId, int bookTitleId, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(f => f.ReaderId == readerId && f.BookTitleId == bookTitleId));

    public Task<IReadOnlyList<FavoriteBook>> GetByReaderAsync(int readerId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FavoriteBook>>(Items
            .Where(f => f.ReaderId == readerId)
            .OrderByDescending(f => f.AddedAt)
            .ToList());
}
