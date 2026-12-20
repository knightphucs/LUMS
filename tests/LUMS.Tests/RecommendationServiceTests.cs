using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>Gợi ý sách cho Độc giả: theo thể loại / tác giả, bỏ sách đã mượn, bổ sung sách mượn nhiều.</summary>
public class RecommendationServiceTests
{
    private const int ReaderId = 10;
    private const int OtherReaderId = 20;

    private readonly FakeBookRepository _books = new();
    private readonly FakeLoanRepository _loans = new();
    private readonly FakeFavoriteRepository _favorites = new();

    private RecommendationService CreateSut() => new(_books, _loans, _favorites);

    private BookTitle AddBook(int id, string category, string author, bool available = true)
    {
        var book = new BookTitle { Id = id, Title = $"Sách {id}", Author = author, Category = category };
        book.Copies.Add(new Copy
        {
            Id = $"B{id}-1", BookTitleId = id, BookTitle = book,
            Status = available ? CopyStatus.SanSang : CopyStatus.DangDuocMuon
        });
        _books.Items.Add(book);
        return book;
    }

    /// <summary>Ghi một lượt mượn của <paramref name="readerId"/> trên bản sao đầu tiên của sách.</summary>
    private void Borrow(BookTitle book, int readerId = ReaderId, bool returned = true)
    {
        var copy = book.Copies.First();
        var loan = new Loan
        {
            CopyId = copy.Id, Copy = copy, ReaderId = readerId,
            BorrowedAt = new DateTime(2026, 12, 1), DueDate = new DateOnly(2026, 12, 15),
            ReturnedDate = returned ? new DateOnly(2026, 12, 10) : null,
            Status = returned ? LoanStatus.DaTra : LoanStatus.DangMuon
        };
        copy.Loans.Add(loan);
        _loans.Items.Add(loan);
    }

    [Fact]
    public async Task GetForReaderAsync_SameCategoryOrAuthor_RecommendedAndBorrowedExcluded()
    {
        var read = AddBook(1, "Lập trình", "An");
        var sameCategory = AddBook(2, "Lập trình", "Bình");
        var sameAuthor = AddBook(3, "Văn học", "An");
        AddBook(4, "Lịch sử", "Chi");
        Borrow(read);

        var result = await CreateSut().GetForReaderAsync(ReaderId, take: 2);

        Assert.Equal(new[] { sameAuthor.Id, sameCategory.Id }.OrderBy(x => x), result.Select(r => r.Id).OrderBy(x => x));
        Assert.DoesNotContain(result, r => r.Id == read.Id);
    }

    [Fact]
    public async Task GetForReaderAsync_CurrentlyBorrowedBook_IsNotRecommended()
    {
        var reading = AddBook(1, "Lập trình", "An", available: false);
        AddBook(2, "Lập trình", "Bình");
        Borrow(reading, returned: false);

        var result = await CreateSut().GetForReaderAsync(ReaderId);

        Assert.DoesNotContain(result, r => r.Id == 1);
        Assert.Contains(result, r => r.Id == 2);
    }

    [Fact]
    public async Task GetForReaderAsync_FavoritesCountAsInterest_AndFavoriteItselfCanBeRecommended()
    {
        var favorite = AddBook(1, "Khoa học", "Dũng");
        var related = AddBook(2, "Khoa học", "Em");
        AddBook(3, "Lịch sử", "Chi");
        _favorites.Items.Add(new FavoriteBook { Id = 1, ReaderId = ReaderId, BookTitleId = 1, BookTitle = favorite });

        var result = await CreateSut().GetForReaderAsync(ReaderId, take: 2);

        // Sách yêu thích chưa mượn vẫn được gợi ý (chỉ sách đã/đang mượn bị loại) và xếp đầu vì khớp cả tác giả lẫn thể loại.
        Assert.Equal(new[] { favorite.Id, related.Id }, result.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task GetForReaderAsync_AuthorMatchRanksAboveCategoryMatch()
    {
        var read = AddBook(1, "Lập trình", "An");
        AddBook(2, "Lập trình", "Bình");
        var sameAuthor = AddBook(3, "Văn học", "An");
        Borrow(read);

        var result = await CreateSut().GetForReaderAsync(ReaderId, take: 1);

        Assert.Equal(sameAuthor.Id, Assert.Single(result).Id);
    }

    [Fact]
    public async Task GetForReaderAsync_NotEnoughRelated_FillsWithMostBorrowedBooks()
    {
        var read = AddBook(1, "Lập trình", "An");
        var related = AddBook(2, "Lập trình", "Bình");
        var popular = AddBook(3, "Lịch sử", "Chi");
        var quiet = AddBook(4, "Địa lý", "Dũng");
        Borrow(read);
        Borrow(popular, OtherReaderId);
        Borrow(popular, OtherReaderId);
        Borrow(quiet, OtherReaderId);

        var result = await CreateSut().GetForReaderAsync(ReaderId, take: 3);

        Assert.Equal(new[] { related.Id, popular.Id, quiet.Id }, result.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task GetForReaderAsync_NewReaderWithNoHistory_GetsMostBorrowedBooks()
    {
        var popular = AddBook(1, "Lập trình", "An");
        var quiet = AddBook(2, "Lịch sử", "Chi");
        Borrow(popular, OtherReaderId);
        Borrow(popular, OtherReaderId);
        Borrow(quiet, OtherReaderId);

        var result = await CreateSut().GetForReaderAsync(ReaderId, take: 2);

        Assert.Equal(new[] { popular.Id, quiet.Id }, result.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task GetForReaderAsync_NeverReturnsDuplicates_AndRespectsTake()
    {
        var read = AddBook(1, "Lập trình", "An");
        for (var i = 2; i <= 10; i++) AddBook(i, "Lập trình", "An");
        Borrow(read);

        var result = await CreateSut().GetForReaderAsync(ReaderId, take: 4);

        Assert.Equal(4, result.Count);
        Assert.Equal(result.Count, result.Select(r => r.Id).Distinct().Count());
    }

    [Fact]
    public async Task GetForReaderAsync_ReaderHasBorrowedEverything_ReturnsEmpty()
    {
        Borrow(AddBook(1, "Lập trình", "An"));

        var result = await CreateSut().GetForReaderAsync(ReaderId);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetForReaderAsync_MapsAvailabilityFromCopies()
    {
        AddBook(1, "Lập trình", "An", available: false);

        var item = Assert.Single(await CreateSut().GetForReaderAsync(ReaderId));

        Assert.Equal(0, item.AvailableCopies);
        Assert.Equal(1, item.TotalCopies);
        Assert.Equal(AvailabilityLevel.OutOfStock, item.Availability);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1000, RecommendationService.MaxTake)]
    public async Task GetForReaderAsync_ClampsTake(int take, int expectedCount)
    {
        for (var i = 1; i <= 30; i++) AddBook(i, "Lập trình", "An");

        var result = await CreateSut().GetForReaderAsync(ReaderId, take);

        Assert.Equal(expectedCount, result.Count);
    }
}
