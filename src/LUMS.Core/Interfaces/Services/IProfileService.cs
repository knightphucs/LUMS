
using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

public interface IProfileService
{
    Task<ProfileDto> GetAsync(int accountId, CancellationToken ct = default);

    Task UpdateProfileAsync(
        int accountId,
        UpdateProfileRequest request,
        CancellationToken ct = default);

    Task ChangePasswordAsync(
        int accountId,
        ChangePasswordRequest request,
        CancellationToken ct = default);

    Task<string> UpdateAvatarAsync(
        int accountId,
        ImageUpload image,
        CancellationToken ct = default);

    Task RemoveAvatarAsync(int accountId, CancellationToken ct = default);
}
