using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface IRecommendationService
{
    /// <summary>
    /// Gợi ý sách cho Độc giả dựa trên lịch sử mượn và sách yêu thích: cùng thể loại hoặc tác giả,
    /// bỏ sách đã/đang mượn; thiếu thì bổ sung sách được mượn nhiều nhất. Không đổi dữ liệu.
    /// </summary>
    Task<IReadOnlyList<BookSummaryDto>> GetForReaderAsync(int readerId, int take = 6, CancellationToken ct = default);
}
