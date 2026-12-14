using LUMS.Core.Entities;

namespace LUMS.Core.Interfaces.Repositories;

public interface IFavoriteRepository : IRepository<FavoriteBook>
{
    /// <summary>Dòng yêu thích của Độc giả cho một đầu sách, CÓ tracking (để bỏ yêu thích). Null nếu chưa có.</summary>
    Task<FavoriteBook?> GetAsync(int readerId, int bookTitleId, CancellationToken ct = default);

    /// <summary>Đã yêu thích đầu sách này chưa (không tracking).</summary>
    Task<bool> ExistsAsync(int readerId, int bookTitleId, CancellationToken ct = default);

    /// <summary>Các đầu sách yêu thích của Độc giả kèm thông tin sách, mới thêm lên đầu.</summary>
    Task<IReadOnlyList<FavoriteBook>> GetByReaderAsync(int readerId, CancellationToken ct = default);
}
