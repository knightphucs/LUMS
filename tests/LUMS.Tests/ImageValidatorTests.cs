using System.Text;
using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;
using LUMS.Core.Services;

namespace LUMS.Tests;

public class ImageValidatorTests
{
    internal static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01 };
    internal static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
    internal static readonly byte[] Webp = Encoding.ASCII.GetBytes("RIFF\x24\x00\x00\x00WEBPVP8 ");

    internal static ImageUpload Upload(byte[] bytes) => new(new MemoryStream(bytes), bytes.Length);

    [Fact]
    public void Validate_Jpeg_ReturnsJpg() => Assert.Equal(".jpg", ImageValidator.Validate(Upload(Jpeg)));

    [Fact]
    public void Validate_Png_ReturnsPng() => Assert.Equal(".png", ImageValidator.Validate(Upload(Png)));

    [Fact]
    public void Validate_Webp_ReturnsWebp() => Assert.Equal(".webp", ImageValidator.Validate(Upload(Webp)));

    [Fact]
    public void Validate_PngBytesWhateverTheName_ReturnsPng()
    {
        // Không có tên file nào được truyền vào: định dạng chỉ do nội dung quyết định.
        var upload = Upload(Png);
        Assert.Equal(".png", ImageValidator.Validate(upload));
    }

    [Theory]
    [InlineData("GIF89a\x01\x00\x01\x00\x00\x00")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>")]
    [InlineData("hello world, not an image")]
    [InlineData("RIFF\x24\x00\x00\x00WAVEfmt ")]
    public void Validate_NotSupported_Throws(string content)
    {
        var ex = Assert.Throws<DomainException>(() => ImageValidator.Validate(Upload(Encoding.Latin1.GetBytes(content))));
        Assert.Equal("Ảnh phải là JPG, PNG hoặc WebP.", ex.Message);
    }

    [Fact]
    public void Validate_Null_Throws()
    {
        var ex = Assert.Throws<DomainException>(() => ImageValidator.Validate(null));
        Assert.Equal("Vui lòng chọn một tệp ảnh.", ex.Message);
    }

    [Fact]
    public void Validate_Empty_Throws()
    {
        var ex = Assert.Throws<DomainException>(() => ImageValidator.Validate(Upload(Array.Empty<byte>())));
        Assert.Equal("Vui lòng chọn một tệp ảnh.", ex.Message);
    }

    [Fact]
    public void Validate_TooLarge_Throws()
    {
        var upload = new ImageUpload(new MemoryStream(Png), ImageValidator.MaxBytes + 1);
        var ex = Assert.Throws<DomainException>(() => ImageValidator.Validate(upload));
        Assert.Equal("Ảnh tối đa 2 MB.", ex.Message);
    }

    [Fact]
    public void Validate_ExactlyMax_Accepted()
    {
        var upload = new ImageUpload(new MemoryStream(Png), ImageValidator.MaxBytes);
        Assert.Equal(".png", ImageValidator.Validate(upload));
    }

    [Fact]
    public void Validate_RewindsStream()
    {
        var upload = Upload(Jpeg);
        ImageValidator.Validate(upload);
        Assert.Equal(0, upload.Content.Position);
    }
}
