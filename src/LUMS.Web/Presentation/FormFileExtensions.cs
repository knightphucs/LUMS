using LUMS.Core.Dtos;

namespace LUMS.Web.Presentation;

public static class FormFileExtensions
{
    /// <summary>Giới hạn kích thước request cho action tải ảnh (lớp chặn sớm; giới hạn 2 MB thật nằm ở Core).</summary>
    public const long UploadRequestLimit = 3 * 1024 * 1024;

    /// <summary>IFormFile → ImageUpload cho Core; null nếu người dùng không chọn file.</summary>
    public static ImageUpload? ToUpload(this IFormFile? file) =>
        file is null || file.Length == 0 ? null : new ImageUpload(file.OpenReadStream(), file.Length);
}
