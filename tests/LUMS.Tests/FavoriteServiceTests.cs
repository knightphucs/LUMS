using LUMS.Core.Entities;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;
using LUMS.Tests.Fakes;

namespace LUMS.Tests;

/// <summary>Sách yêu thích của Độc giả: thêm, bỏ, xem danh sách.</summary>
public class FavoriteServiceTests
{
    private const int ReaderId = 10;
    private const int OtherReaderId = 20;

    private readonly FakeFavoriteRepository _favorites = new();
    private readonly FakeBookRepository _books = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 15, 9, 0, 0));

    private FavoriteService CreateSut() => new(_favorites, _books, _uow, _clock);

    private BookTitle AddBook(int id)
    {
        var book = new BookTitle { Id = id, Title = $"Sách {id}", Author = "Tác giả", Category = "Giáo trình" };
        _books.Items.Add(book);
        return book;
    }

    [Fact]
    public async Task AddAsync_NewBook_SavesOneRowWithClockTime()
    {
        AddBook(1);

        await CreateSut().AddAsync(ReaderId, 1);

        var row = Assert.Single(_favorites.Items);
        Assert.Equal(ReaderId, row.ReaderId);
        Assert.Equal(1, row.BookTitleId);
        Assert.Equal(_clock.Now, row.AddedAt);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task AddAsync_AlreadyFavorite_DoesNotCreateSecondRow()
    {
        AddBook(1);
        var sut = CreateSut();
        await sut.AddAsync(ReaderId, 1);

        await sut.AddAsync(ReaderId, 1);

        Assert.Single(_favorites.Items);
        Assert.Equal(1, _uow.SaveCount);
    }

    [Fact]
    public async Task AddAsync_UnknownBook_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().AddAsync(ReaderId, 99));

        Assert.Empty(_favorites.Items);
        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task AddAsync_DifferentReaders_KeepSeparateRows()
    {
        AddBook(1);
        var sut = CreateSut();

        await sut.AddAsync(ReaderId, 1);
        await sut.AddAsync(OtherReaderId, 1);

        Assert.Equal(2, _favorites.Items.Count);
        Assert.True(await sut.IsFavoriteAsync(ReaderId, 1));
        Assert.True(await sut.IsFavoriteAsync(OtherReaderId, 1));
    }

    [Fact]
    public async Task RemoveAsync_ExistingFavorite_RemovesOnlyThatReadersRow()
    {
        AddBook(1);
        var sut = CreateSut();
        await sut.AddAsync(ReaderId, 1);
        await sut.AddAsync(OtherReaderId, 1);

        await sut.RemoveAsync(ReaderId, 1);

        Assert.False(await sut.IsFavoriteAsync(ReaderId, 1));
        Assert.True(await sut.IsFavoriteAsync(OtherReaderId, 1));
    }

    [Fact]
    public async Task RemoveAsync_NotFavorite_DoesNothing()
    {
        AddBook(1);

        await CreateSut().RemoveAsync(ReaderId, 1);

        Assert.Equal(0, _uow.SaveCount);
    }

    [Fact]
    public async Task GetMyFavoritesAsync_ReturnsNewestFirstAndOnlyMine()
    {
        var first = AddBook(1);
        var second = AddBook(2);
        AddBook(3);
        _favorites.Items.Add(new FavoriteBook { ReaderId = ReaderId, BookTitleId = 1, BookTitle = first, AddedAt = new DateTime(2026, 12, 1) });
        _favorites.Items.Add(new FavoriteBook { ReaderId = ReaderId, BookTitleId = 2, BookTitle = second, AddedAt = new DateTime(2026, 12, 10) });
        _favorites.Items.Add(new FavoriteBook { ReaderId = OtherReaderId, BookTitleId = 3, BookTitle = _books.Items[2], AddedAt = new DateTime(2026, 12, 12) });

        var list = await CreateSut().GetMyFavoritesAsync(ReaderId);

        Assert.Equal(new[] { 2, 1 }, list.Select(f => f.BookTitleId));
        Assert.Equal("Sách 2", list[0].Title);
    }
}
