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

    /// <summary>Duyệt nhiều tài khoản chờ xác nhận một lượt; tài khoản không duyệt được (đã duyệt, không tồn tại...) được đếm riêng.</summary>
    Task<BulkApproveResult> ApproveManyAsync(IReadOnlyCollection<int> ids, int adminId, CancellationToken ct = default);
}
