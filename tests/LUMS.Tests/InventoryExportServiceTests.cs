using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>FR-02-05: xuất Excel kiểm kê theo bộ lọc hiện tại, bỏ phân trang, rỗng thì báo "không có gì để xuất".</summary>
public class InventoryExportServiceTests
{
    private readonly FakeBookRepository _books = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 14, 9, 0, 0));
    private readonly RecordingExporter _exporter = new();

    private InventoryExportService CreateSut() => new(
        new BookService(_books, new FakeUnitOfWork(), _clock, new FakeFileStorage(), new FakeReservationRepository(), new FakeSystemLogRepository(), new FakeNotificationRepository()), _exporter, _clock);

    private void AddBook(int id, string title, string category = "CNTT", bool available = true) =>
        _books.Items.Add(new BookTitle
        {
            Id = id, Title = title, Author = "Tác giả", Category = category, Isbn = $"978000000{id:D4}", DefaultShelf = "A1",
            Copies = { new Copy { Id = $"C{id}", BookTitleId = id, Status = available ? CopyStatus.SanSang : CopyStatus.DangDuocMuon } }
        });

    [Fact]
    public async Task ExportBooksAsync_WithManyBooks_ExportsAllPagesNotJustTheFirst()
    {
        for (var i = 1; i <= 120; i++) AddBook(i, $"Sách {i:D3}");

        await CreateSut().ExportBooksAsync(new BookSearchCriteria());

        Assert.Equal(120, _exporter.LastBooks!.Count);
        Assert.Equal(120, _exporter.LastBooks.Select(b => b.Id).Distinct().Count());
    }

    [Fact]
    public async Task ExportBooksAsync_RespectsCurrentFilter()
    {
        AddBook(1, "Giải tích", "Toán");
        AddBook(2, "Lập trình C#", "CNTT");
        AddBook(3, "Cấu trúc dữ liệu", "CNTT", available: false);

        await CreateSut().ExportBooksAsync(new BookSearchCriteria { Category = "CNTT", InStock = true });

        var only = Assert.Single(_exporter.LastBooks!);
        Assert.Equal(2, only.Id);
    }

    [Fact]
    public async Task ExportBooksAsync_PassesClockTimeToExporter()
    {
        AddBook(1, "Giải tích");

        await CreateSut().ExportBooksAsync(new BookSearchCriteria());

        Assert.Equal(_clock.Now, _exporter.LastGeneratedAt);
    }

    [Fact]
    public async Task ExportBooksAsync_WhenNothingMatches_ThrowsAndDoesNotCallExporter()
    {
        AddBook(1, "Giải tích");

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => CreateSut().ExportBooksAsync(new BookSearchCriteria { Keyword = "không-có-sách-này" }));

        Assert.Contains("không có", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(_exporter.LastBooks);
    }

    private sealed class RecordingExporter : IBookInventoryExporter
    {
        public IReadOnlyList<BookSummaryDto>? LastBooks { get; private set; }
        public DateTime? LastGeneratedAt { get; private set; }

        public ExportFile Export(IReadOnlyList<BookSummaryDto> books, DateTime generatedAt)
        {
            LastBooks = books;
            LastGeneratedAt = generatedAt;
            return new ExportFile(new byte[] { 1 }, "x.xlsx", "application/octet-stream");
        }
    }
}
