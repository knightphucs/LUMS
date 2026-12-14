using LUMS.Core.Entities;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LUMS.Infrastructure.Repositories;

public class FavoriteRepository : EfRepository<FavoriteBook>, IFavoriteRepository
{
    public FavoriteRepository(LumsDbContext db) : base(db)
    {
    }

    public Task<FavoriteBook?> GetAsync(int readerId, int bookTitleId, CancellationToken ct = default) =>
        Db.Favorites.FirstOrDefaultAsync(f => f.ReaderId == readerId && f.BookTitleId == bookTitleId, ct);

    public Task<bool> ExistsAsync(int readerId, int bookTitleId, CancellationToken ct = default) =>
        Db.Favorites.AsNoTracking().AnyAsync(f => f.ReaderId == readerId && f.BookTitleId == bookTitleId, ct);

    public async Task<IReadOnlyList<FavoriteBook>> GetByReaderAsync(int readerId, CancellationToken ct = default) =>
        await Db.Favorites
            .AsNoTracking()
            .Include(f => f.BookTitle)
            .Where(f => f.ReaderId == readerId)
            .OrderByDescending(f => f.AddedAt)
            .ThenByDescending(f => f.Id)
            .ToListAsync(ct);
}
