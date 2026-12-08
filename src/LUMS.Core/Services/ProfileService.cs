using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

public class ProfileService : IProfileService
{
    private readonly IAccountRepository _accounts;
    private readonly IUnitOfWork _uow;
    private readonly IFileStorage _files;

    public ProfileService(IAccountRepository accounts, IUnitOfWork uow, IFileStorage files)
    {
        _accounts = accounts;
        _uow = uow;
        _files = files;
    }

    public async Task<ProfileDto> GetAsync(int accountId, CancellationToken ct = default)
    {
        var a = await FindAsync(accountId, ct);
        return new ProfileDto(
            a.Id, a.FullName, a.Email, a.Code, a.PhoneNumber, a.Role, a.ReaderType, a.AvatarImage, a.CreatedAt);
    }

    public async Task<string> UpdateAvatarAsync(int accountId, ImageUpload image, CancellationToken ct = default)
    {
        ImageValidator.Validate(image);
        var account = await FindAsync(accountId, ct);

        var url = await ImageReplacer.ReplaceAsync(
            _files, _uow, ImageFolders.Avatars, account.AvatarImage, image, remove: false,
            u => account.AvatarImage = u, ct);
        return url!;
    }

    public async Task RemoveAvatarAsync(int accountId, CancellationToken ct = default)
    {
        var account = await FindAsync(accountId, ct);
        await ImageReplacer.ReplaceAsync(
            _files, _uow, ImageFolders.Avatars, account.AvatarImage, null, remove: true,
            u => account.AvatarImage = u, ct);
    }

    private async Task<Account> FindAsync(int accountId, CancellationToken ct) =>
        await _accounts.GetByIdAsync(accountId, ct) ?? throw new NotFoundException("Không tìm thấy tài khoản.");
}
