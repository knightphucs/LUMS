using LUMS.Core.Dtos;

namespace LUMS.Core.Interfaces.Services;

/// <summary>Quản lý tài khoản dành cho Admin (FR-03-01).</summary>
public interface IAccountService
{
    Task<PagedResult<ManagedAccountDto>> SearchAsync(AccountSearchCriteria criteria, CancellationToken ct = default);
    Task<ManagedAccountDto> GetAsync(int id, CancellationToken ct = default);
    Task<ManagedAccountDto> CreateAsync(CreateAccountRequest request, int adminId, CancellationToken ct = default);
    Task<ManagedAccountDto> UpdateAsync(int id, UpdateAccountRequest request, int adminId, CancellationToken ct = default);
    Task<ManagedAccountDto> LockAsync(int id, int adminId, CancellationToken ct = default);
    Task<ManagedAccountDto> UnlockAsync(int id, int adminId, CancellationToken ct = default);
    Task<ManagedAccountDto> ApproveAsync(int id, int adminId, CancellationToken ct = default);
}
