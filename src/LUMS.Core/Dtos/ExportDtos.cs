namespace LUMS.Core.Dtos;

/// <summary>Tệp được tạo để tải xuống (FR-02-05): nội dung, tên tệp an toàn và Content-Type.</summary>
public record ExportFile(byte[] Content, string FileName, string ContentType);
