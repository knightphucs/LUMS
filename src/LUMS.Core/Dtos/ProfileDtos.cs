
using System.ComponentModel.DataAnnotations;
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

    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100, ErrorMessage = "Họ tên không được vượt quá 100 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(100, ErrorMessage = "Email không được vượt quá 100 ký tự.")]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [StringLength(15, ErrorMessage = "Số điện thoại không được vượt quá 15 ký tự.")]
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

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu mới.")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
