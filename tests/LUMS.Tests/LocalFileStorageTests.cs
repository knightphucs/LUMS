using LUMS.Core.Interfaces.Common;
using LUMS.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace LUMS.Tests;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _base = Path.Combine(Path.GetTempPath(), "lums-fs-" + Guid.NewGuid().ToString("N"));
    private readonly string _root;

    public LocalFileStorageTests()
    {
        _root = Path.Combine(_base, "uploads");
        Directory.CreateDirectory(_base);
    }

    public void Dispose()
    {
        if (Directory.Exists(_base))
        {
            Directory.Delete(_base, recursive: true);
        }
    }

    private LocalFileStorage CreateSut() =>
        new(Options.Create(new FileStorageOptions { RootPath = _root, RequestPath = "/uploads" }));

    private string PhysicalPath(string url) =>
        Path.Combine(_root, url["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar));

    [Fact]
    public async Task Save_WritesFileAndReturnsUrl()
    {
        var bytes = new byte[] { 1, 2, 3, 4 };

        var url = await CreateSut().SaveAsync(new MemoryStream(bytes), ImageFolders.Books, ".png");

        Assert.StartsWith("/uploads/books/", url);
        Assert.EndsWith(".png", url);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(PhysicalPath(url)));
    }

    [Fact]
    public async Task Save_TwiceSameContent_UsesDifferentNames()
    {
        var sut = CreateSut();
        var a = await sut.SaveAsync(new MemoryStream(new byte[] { 1 }), ImageFolders.Avatars, ".jpg");
        var b = await sut.SaveAsync(new MemoryStream(new byte[] { 1 }), ImageFolders.Avatars, ".jpg");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public async Task Delete_RemovesFile()
    {
        var sut = CreateSut();
        var url = await sut.SaveAsync(new MemoryStream(new byte[] { 9 }), ImageFolders.Books, ".jpg");

        await sut.DeleteAsync(url);

        Assert.False(File.Exists(PhysicalPath(url)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/uploads/books/khong-ton-tai.jpg")]
    public async Task Delete_NullOrMissing_NoThrow(string? url)
    {
        await CreateSut().DeleteAsync(url);
    }

    [Fact]
    public async Task Delete_OutsideUploads_DoesNothing()
    {
        // File nằm cạnh thư mục uploads, URL không thuộc /uploads → không được đụng tới.
        var css = Path.Combine(_base, "site.css");
        await File.WriteAllTextAsync(css, "x");

        await CreateSut().DeleteAsync("/site.css");

        Assert.True(File.Exists(css));
    }

    [Theory]
    [InlineData("/uploads/../secret.txt")]
    [InlineData("/uploads/books/../../secret.txt")]
    [InlineData("/uploads/..\\secret.txt")]
    public async Task Delete_PathTraversal_DoesNothing(string url)
    {
        var secret = Path.Combine(_base, "secret.txt");
        await File.WriteAllTextAsync(secret, "x");

        await CreateSut().DeleteAsync(url);

        Assert.True(File.Exists(secret));
    }
}
