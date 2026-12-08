using LUMS.Core.Dtos;
using LUMS.Core.Interfaces.Common;

namespace LUMS.Core.Services;

/// <summary>
/// Đổi/gỡ ảnh của một entity rồi lưu DB, theo thứ tự an toàn:
/// lưu file mới → gán URL → SaveChanges (lỗi thì xóa file mới, ném tiếp) → xóa file cũ.
/// Người gọi phải kiểm tra ảnh (ImageValidator) và mọi dữ liệu khác TRƯỚC khi sửa entity.
/// </summary>
internal static class ImageReplacer
{
    /// <param name="newImage">Ảnh mới; null = không đổi ảnh.</param>
    /// <param name="remove">Gỡ ảnh hiện tại (bị bỏ qua nếu có ảnh mới).</param>
    /// <param name="assign">Gán URL (hoặc null) vào entity.</param>
    /// <returns>URL ảnh sau khi lưu.</returns>
    public static async Task<string?> ReplaceAsync(
        IFileStorage storage,
        IUnitOfWork uow,
        string folder,
        string? oldUrl,
        ImageUpload? newImage,
        bool remove,
        Action<string?> assign,
        CancellationToken ct)
    {
        string? newUrl = null;
        var changed = false;

        if (newImage is not null)
        {
            var extension = ImageValidator.Validate(newImage);
            newUrl = await storage.SaveAsync(newImage.Content, folder, extension, ct);
            assign(newUrl);
            changed = true;
        }
        else if (remove && oldUrl is not null)
        {
            assign(null);
            changed = true;
        }

        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(newUrl, CancellationToken.None);
            throw;
        }

        if (changed && oldUrl is not null)
        {
            await storage.DeleteAsync(oldUrl, CancellationToken.None);
        }

        return changed ? newUrl : oldUrl;
    }
}
