
using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LUMS.Infrastructure.Repositories;

public class AccountRepository : EfRepository<Account>, IAccountRepository
{
    public AccountRepository(LumsDbContext db) : base(db)
    {
    }

    public Task<Account?> GetByLoginAsync(string emailOrCode, CancellationToken ct = default) =>
        Db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Email == emailOrCode || a.Code == emailOrCode, ct);

    public Task<Account?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        Db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Email == email, ct);

    public Task<int> CountAsync(CancellationToken ct = default) =>
        Db.Accounts.CountAsync(ct);

    public async Task<IReadOnlyList<int>> GetActiveIdsByRolesAsync(
        IReadOnlyCollection<Role> roles, CancellationToken ct = default) =>
        await Db.Accounts.AsNoTracking()
            .Where(a => a.Status == AccountStatus.HoatDong && roles.Contains(a.Role))
            .Select(a => a.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Account>> GetRecentAsync(int take, CancellationToken ct = default) =>
        await Db.Accounts.AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Take(take)
            .ToListAsync(ct);

    public async Task<PagedResult<ManagedAccountDto>> SearchAsync(
        Role? role, AccountStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Db.Accounts.AsNoTracking();
        if (role is { } accountRole)
            query = query.Where(a => a.Role == accountRole);
        if (status is { } accountStatus)
            query = query.Where(a => a.Status == accountStatus);

        var total = await query.CountAsync(ct);
        page = Math.Min(page, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var items = await query.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new ManagedAccountDto(a.Id, a.FullName, a.Email, a.Code, a.Role, a.Status, a.ReaderType, a.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<ManagedAccountDto>(items, total, page, pageSize);
    }

    public async Task<(bool Email, bool Code)> GetLoginConflictsAsync(
        string email, string code, int? excludedId, CancellationToken ct = default)
    {
        // Email và mã dùng chung ô đăng nhập. Kiểm tra cả hai cột để không chọn nhầm tài khoản.
        var accounts = Db.Accounts.AsNoTracking().Where(a => a.Id != excludedId);
        var emailTaken = await accounts.AnyAsync(a => a.Email == email || a.Code == email, ct);
        var codeTaken = await accounts.AnyAsync(a => a.Code == code || a.Email == code, ct);
        return (emailTaken, codeTaken);
    }

    public Task<AccountAccessDto?> GetAccessAsync(int id, CancellationToken ct = default) =>
        Db.Accounts.AsNoTracking().Where(a => a.Id == id)
            .Select(a => new AccountAccessDto(a.Role, a.Status, a.Code))
            .SingleOrDefaultAsync(ct);

    public void UpdateLoginState(Account account)
    {
        var entry = Db.Attach(account);
        entry.Property(a => a.FailedLoginCount).IsModified = true;
        entry.Property(a => a.LockoutEnd).IsModified = true;
    }
}
