using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

/// <summary>Thông tin trang "Hồ sơ của tôi" (chỉ đọc, trừ ảnh đại diện).</summary>
public record ProfileDto(
    int Id,
    string FullName,
    string Email,
    string Code,
    string? PhoneNumber,
    Role Role,
    ReaderType? ReaderType,
    string? AvatarImage,
    DateTime CreatedAt);
