using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>Sách yêu thích của Độc giả (mở rộng ngoài SRS: nút "Thêm yêu thích" của wireframe trang chi tiết sách).</summary>
public class FavoriteService : IFavoriteService
{
    private readonly IFavoriteRepository _favorites;
    private readonly IBookRepository _books;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;

    public FavoriteService(IFavoriteRepository favorites, IBookRepository books, IUnitOfWork uow, IClock clock)
    {
        _favorites = favorites;
        _books = books;
        _uow = uow;
        _clock = clock;
    }

    public async Task<IReadOnlyList<FavoriteDto>> GetMyFavoritesAsync(int readerId, CancellationToken ct = default)
    {
        var items = await _favorites.GetByReaderAsync(readerId, ct);
        return items
            .Select(f => new FavoriteDto(
                f.BookTitleId, f.BookTitle.Title, f.BookTitle.Author, f.BookTitle.Category, f.BookTitle.CoverImage, f.AddedAt))
            .ToList();
    }

    public Task<bool> IsFavoriteAsync(int readerId, int bookTitleId, CancellationToken ct = default) =>
        _favorites.ExistsAsync(readerId, bookTitleId, ct);

    public async Task AddAsync(int readerId, int bookTitleId, CancellationToken ct = default)
    {
        if (await _books.GetByIdAsync(bookTitleId, ct) is null)
        {
            throw new NotFoundException("Không tìm thấy đầu sách.");
        }

        if (await _favorites.ExistsAsync(readerId, bookTitleId, ct))
        {
            return;
        }

        await _favorites.AddAsync(new FavoriteBook
        {
            ReaderId = readerId,
            BookTitleId = bookTitleId,
            AddedAt = _clock.Now
        }, ct);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task RemoveAsync(int readerId, int bookTitleId, CancellationToken ct = default)
    {
        var existing = await _favorites.GetAsync(readerId, bookTitleId, ct);
        if (existing is null)
        {
            return;
        }

        _favorites.Remove(existing);
        await _uow.SaveChangesAsync(ct);
    }
}
