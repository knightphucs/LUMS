using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

/// <summary>
/// Cung cấp các thao tác nghiệp vụ liên quan đến hồ sơ tài khoản.
/// </summary>
public interface IProfileService
{
    /// <summary>
    /// Lấy thông tin hồ sơ của tài khoản.
    /// </summary>
    Task<ProfileDto> GetAsync(
        int accountId,
        CancellationToken ct = default);

    /// <summary>
    /// Cập nhật thông tin cá nhân của tài khoản.
    /// </summary>
    Task UpdateProfileAsync(
        int accountId,
        UpdateProfileRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// Thay đổi mật khẩu của tài khoản.
    /// </summary>
    Task ChangePasswordAsync(
        int accountId,
        ChangePasswordRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// Cập nhật ảnh đại diện của tài khoản và trả về đường dẫn ảnh mới.
    /// </summary>
    Task<string> UpdateAvatarAsync(
        int accountId,
        ImageUpload image,
        CancellationToken ct = default);

    /// <summary>
    /// Gỡ ảnh đại diện của tài khoản.
    /// </summary>
    Task RemoveAvatarAsync(
        int accountId,
        CancellationToken ct = default);
}
