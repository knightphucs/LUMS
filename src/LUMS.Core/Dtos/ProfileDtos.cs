using LUMS.Core.Enums;

namespace LUMS.Core.Dtos;

/// <summary>Thông tin trang "Hồ sơ của tôi".</summary>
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

/// <summary>Dữ liệu cập nhật thông tin cá nhân.</summary>
public sealed class UpdateProfileRequest
{
    public UpdateProfileRequest()
    {
    }

    public UpdateProfileRequest(string fullName, string email, string? phoneNumber)
    {
        FullName = fullName;
        Email = email;
        PhoneNumber = phoneNumber;
    }
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;


    public string? PhoneNumber { get; set; }
}

/// <summary>Dữ liệu đổi mật khẩu.</summary>
public sealed class ChangePasswordRequest
{
    public ChangePasswordRequest()
    {
    }

    public ChangePasswordRequest(
        string currentPassword,
        string newPassword,
        string confirmNewPassword)
    {
        CurrentPassword = currentPassword;
        NewPassword = newPassword;
        ConfirmNewPassword = confirmNewPassword;
    }

    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmNewPassword { get; set; } = string.Empty;
}