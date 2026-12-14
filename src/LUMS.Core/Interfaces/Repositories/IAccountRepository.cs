
using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;

namespace LUMS.Core.Interfaces.Repositories;

public interface IAccountRepository : IRepository<Account>
{
    Task<Account?> GetByLoginAsync(string emailOrCode, CancellationToken ct = default);
    Task<Account?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<bool> ExistsByCodeAsync(string code, CancellationToken ct = default);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default);
    Task<int> CountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Account>> GetRecentAsync(int take, CancellationToken ct = default);

    Task<PagedResult<ManagedAccountDto>> SearchAsync(
        Role? role, AccountStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<(bool Email, bool Code)> GetLoginConflictsAsync(
        string email, string code, int? excludedId, CancellationToken ct = default);
    Task<AccountAccessDto?> GetAccessAsync(int id, CancellationToken ct = default);

    /// <summary>Cập nhật bộ đếm đăng nhập mà không ghi đè thông tin do Admin quản lý.</summary>
    void UpdateLoginState(Account account);
}
