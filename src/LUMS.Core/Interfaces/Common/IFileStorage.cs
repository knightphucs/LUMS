namespace LUMS.Core.Interfaces.Common;

/// <summary>
/// Lưu/xóa file người dùng tải lên. URL trả về là đường dẫn tương đối để lưu vào DB, vd "/uploads/books/ab12….jpg".
/// </summary>
public interface IFileStorage
{
    /// <param name="folder">Thư mục con, xem <see cref="ImageFolders"/>.</param>
    /// <param name="extension">Đuôi đã kiểm tra (".jpg", ".png", ".webp").</param>
    Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default);

    /// <summary>Xóa file theo URL đã lưu. Bỏ qua null, URL ngoài vùng upload hoặc file không còn tồn tại.</summary>
    Task DeleteAsync(string? url, CancellationToken ct = default);
}

public static class ImageFolders
{
    public const string Books = "books";
    public const string Avatars = "avatars";
}
