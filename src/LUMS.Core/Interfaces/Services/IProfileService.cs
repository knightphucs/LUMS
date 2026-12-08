using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

/// <summary>Trang "Hồ sơ của tôi": người dùng tự xem thông tin và đổi/gỡ ảnh đại diện của chính mình.</summary>
public interface IProfileService
{
    Task<ProfileDto> GetAsync(int accountId, CancellationToken ct = default);

    /// <returns>URL ảnh đại diện mới.</returns>
    Task<string> UpdateAvatarAsync(int accountId, ImageUpload image, CancellationToken ct = default);

    Task RemoveAvatarAsync(int accountId, CancellationToken ct = default);
}
