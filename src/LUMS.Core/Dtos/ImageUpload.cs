namespace LUMS.Core.Dtos;

/// <summary>
/// Ảnh người dùng tải lên, đã tách khỏi ASP.NET (controller chuyển IFormFile sang đây).
/// Cố ý KHÔNG mang tên file gốc: định dạng và đuôi lưu chỉ do nội dung quyết định (ImageValidator).
/// </summary>
public record ImageUpload(Stream Content, long Length);
