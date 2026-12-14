namespace LUMS.Core.Interfaces.Common;

/// <summary>Mã hóa/chống giả mạo chuỗi dữ liệu của liên kết đặt lại mật khẩu (FR-00-03). Cài đặt ở Infrastructure bằng ASP.NET Core Data Protection.</summary>
public interface IPasswordResetTokenProtector
{
    string Protect(string payload);

    /// <summary>Trả về dữ liệu gốc; null nếu token sai, bị sửa hoặc không đọc được.</summary>
    string? Unprotect(string token);
}
