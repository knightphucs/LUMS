using LUMS.Core.Enums;

namespace LUMS.Core.Entities;

/// <summary>Thông báo trong ứng dụng gửi tới một tài khoản (chuông thông báo, trang /Notifications).</summary>
public class Notification
{
    public const int MessageMaxLength = 500;
    public const int UrlMaxLength = 200;
    public const int DedupKeyMaxLength = 100;

    public int Id { get; set; }

    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public NotificationType Type { get; set; }

    public string Message { get; set; } = string.Empty;

    /// <summary>Đường dẫn nội bộ (bắt đầu bằng "/") để mở khi bấm vào thông báo; null nếu không có trang đích.</summary>
    public string? Url { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Thời điểm đọc; null = chưa đọc.</summary>
    public DateTime? ReadAt { get; set; }

    /// <summary>
    /// Khóa chống gửi trùng cho thông báo nhắc định kỳ (ví dụ "due:12:20261224"); mỗi (tài khoản, khóa) tối đa một dòng.
    /// Null với thông báo sự kiện thông thường.
    /// </summary>
    public string? DedupKey { get; set; }

    public bool IsRead => ReadAt is not null;
}
