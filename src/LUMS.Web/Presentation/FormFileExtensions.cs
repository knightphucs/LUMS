using LUMS.Core.Dtos;

namespace LUMS.Web.Presentation;

public static class FormFileExtensions
{
    /// <summary>
    /// Giới hạn kích thước request cho action tải ảnh — chỉ là lớp chặn file quá khổ. Cố ý rộng hơn nhiều so với
    /// giới hạn 2 MB thật (ImageValidator ở Core): ảnh điện thoại 3–8 MB phải tới được Core để nhận thông báo
    /// "Ảnh tối đa 2 MB." thay vì bị Kestrel cắt request thành trang lỗi.
    /// </summary>
    public const long UploadRequestLimit = 20 * 1024 * 1024;

    /// <summary>IFormFile → ImageUpload cho Core; null nếu người dùng không chọn file.</summary>
    public static ImageUpload? ToUpload(this IFormFile? file) =>
        file is null || file.Length == 0 ? null : new ImageUpload(file.OpenReadStream(), file.Length);
}
