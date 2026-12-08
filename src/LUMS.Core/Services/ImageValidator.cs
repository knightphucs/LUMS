using LUMS.Core.Dtos;
using LUMS.Core.Exceptions;

namespace LUMS.Core.Services;

/// <summary>
/// Kiểm tra ảnh tải lên: chỉ JPG, PNG, WebP, tối đa 2 MB. Nhận dạng bằng chữ ký đầu file
/// (không tin tên/đuôi/Content-Type do trình duyệt gửi) và trả về đuôi chuẩn để đặt tên file lưu.
/// </summary>
public static class ImageValidator
{
    public const long MaxBytes = 2 * 1024 * 1024;

    private const int HeaderLength = 12;

    public static string Validate(ImageUpload? image)
    {
        if (image is null || image.Length <= 0)
        {
            throw new DomainException("Vui lòng chọn một tệp ảnh.");
        }

        if (image.Length > MaxBytes)
        {
            throw new DomainException("Ảnh tối đa 2 MB.");
        }

        var header = new byte[HeaderLength];
        var read = 0;
        int n;
        while (read < HeaderLength && (n = image.Content.Read(header, read, HeaderLength - read)) > 0)
        {
            read += n;
        }

        if (image.Content.CanSeek)
        {
            image.Content.Position = 0;
        }

        return Detect(header.AsSpan(0, read))
               ?? throw new DomainException("Ảnh phải là JPG, PNG hoặc WebP.");
    }

    private static string? Detect(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF)
        {
            return ".jpg";
        }

        if (h.Length >= 8 && h[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return ".png";
        }

        if (h.Length >= 12 && h[..4].SequenceEqual("RIFF"u8) && h[8..12].SequenceEqual("WEBP"u8))
        {
            return ".webp";
        }

        return null;
    }
}
