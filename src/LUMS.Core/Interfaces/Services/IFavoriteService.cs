using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface IFavoriteService
{
    /// <summary>Danh sách sách yêu thích của Độc giả, mới thêm lên đầu.</summary>
    Task<IReadOnlyList<FavoriteDto>> GetMyFavoritesAsync(int readerId, CancellationToken ct = default);

    /// <summary>Độc giả đã yêu thích đầu sách này chưa.</summary>
    Task<bool> IsFavoriteAsync(int readerId, int bookTitleId, CancellationToken ct = default);

    /// <summary>
    /// Thêm đầu sách vào danh sách yêu thích. Đã có sẵn thì bỏ qua (không lỗi, không tạo dòng thứ hai).
    /// Đầu sách không tồn tại → NotFoundException.
    /// </summary>
    Task AddAsync(int readerId, int bookTitleId, CancellationToken ct = default);

    /// <summary>Bỏ đầu sách khỏi danh sách yêu thích. Chưa có thì bỏ qua (không lỗi).</summary>
    Task RemoveAsync(int readerId, int bookTitleId, CancellationToken ct = default);
}
