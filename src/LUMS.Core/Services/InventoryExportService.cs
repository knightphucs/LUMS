using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>FR-02-05: gom toàn bộ đầu sách khớp bộ lọc rồi giao cho exporter tạo tệp Excel kiểm kê.</summary>
public class InventoryExportService : IInventoryExportService
{
    /// <summary>Giới hạn an toàn để một lần xuất không làm cạn bộ nhớ.</summary>
    public const int MaxRows = 10_000;

    private readonly IBookService _books;
    private readonly IBookInventoryExporter _exporter;
    private readonly IClock _clock;

    public InventoryExportService(IBookService books, IBookInventoryExporter exporter, IClock clock)
    {
        _books = books;
        _exporter = exporter;
        _clock = clock;
    }

    public async Task<ExportFile> ExportBooksAsync(BookSearchCriteria filter, CancellationToken ct = default)
    {
        var rows = new List<BookSummaryDto>();
        var page = 1;
        while (rows.Count < MaxRows)
        {
            var result = await _books.SearchAsync(new BookSearchCriteria
            {
                Keyword = filter.Keyword,
                Category = filter.Category,
                Author = filter.Author,
                InStock = filter.InStock,
                Page = page,
                PageSize = BookSearchCriteria.MaxPageSize
            }, ct);

            rows.AddRange(result.Items);
            if (result.Items.Count == 0 || rows.Count >= result.TotalCount)
            {
                break;
            }

            page++;
        }

        if (rows.Count == 0)
        {
            throw new DomainException("Không có đầu sách nào phù hợp bộ lọc để xuất.");
        }

        return _exporter.Export(rows.Take(MaxRows).ToList(), _clock.Now);
    }
}
