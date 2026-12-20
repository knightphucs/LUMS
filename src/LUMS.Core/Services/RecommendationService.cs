using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>Gợi ý sách cho Độc giả (chỉ đọc, không đổi schema).</summary>
public class RecommendationService : IRecommendationService
{
    public const int MaxTake = 12;

    /// <summary>Chỉ xét các lượt mượn gần nhất để lấy sở thích và danh sách sách cần loại.</summary>
    private const int HistoryLimit = 200;

    /// <summary>Số ứng viên lấy từ kho trước khi chấm điểm, đủ rộng để chọn lại theo mức liên quan.</summary>
    private const int CandidatePool = 50;

    private readonly IBookRepository _books;
    private readonly ILoanRepository _loans;
    private readonly IFavoriteRepository _favorites;

    public RecommendationService(IBookRepository books, ILoanRepository loans, IFavoriteRepository favorites)
    {
        _books = books;
        _loans = loans;
        _favorites = favorites;
    }

    public async Task<IReadOnlyList<BookSummaryDto>> GetForReaderAsync(
        int readerId, int take = 6, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, MaxTake);

        var history = await _loans.GetByReaderAsync(readerId, 1, HistoryLimit, ct);
        var favorites = await _favorites.GetByReaderAsync(readerId, ct);

        // Sách đã mượn (kể cả đang mượn) không gợi ý lại; sách yêu thích vẫn có thể được gợi ý.
        var borrowed = history.Items.Select(l => l.Copy.BookTitle).ToList();
        var excludeIds = borrowed.Select(b => b.Id).Distinct().ToList();

        // Sở thích = thể loại / tác giả của sách đã mượn và sách yêu thích, càng xuất hiện nhiều càng nặng.
        var signals = borrowed.Concat(favorites.Select(f => f.BookTitle)).ToList();
        var categoryWeight = signals.GroupBy(b => b.Category).ToDictionary(g => g.Key, g => g.Count());
        var authorWeight = signals.GroupBy(b => b.Author).ToDictionary(g => g.Key, g => g.Count());

        var result = new List<BookTitle>();
        if (signals.Count > 0)
        {
            var candidates = await _books.GetRecommendationCandidatesAsync(
                categoryWeight.Keys.ToList(), authorWeight.Keys.ToList(), excludeIds, CandidatePool, ct);

            // OrderByDescending ổn định: cùng điểm thì giữ thứ tự "được mượn nhiều" từ kho.
            result.AddRange(candidates
                .OrderByDescending(b =>
                    2 * authorWeight.GetValueOrDefault(b.Author) + categoryWeight.GetValueOrDefault(b.Category))
                .Take(take));
        }

        if (result.Count < take)
        {
            var skip = excludeIds.Concat(result.Select(b => b.Id)).Distinct().ToList();
            result.AddRange(await _books.GetMostBorrowedAsync(skip, take - result.Count, ct));
        }

        return result.Select(ToSummary).ToList();
    }

    private static BookSummaryDto ToSummary(BookTitle b)
    {
        var available = b.Copies.Count(c => c.Status == CopyStatus.SanSang);
        var level = available <= 0 ? AvailabilityLevel.OutOfStock
            : available <= BookService.LowStockThreshold ? AvailabilityLevel.Low
            : AvailabilityLevel.Available;
        return new BookSummaryDto(
            b.Id, b.Title, b.Author, b.Category, b.DefaultShelf, b.CoverImage,
            available, b.Copies.Count, level, b.Isbn);
    }
}
