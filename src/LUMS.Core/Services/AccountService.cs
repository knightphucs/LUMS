using System.ComponentModel.DataAnnotations;
using LUMS.Core.Dtos;
using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

public sealed class AccountService(
    IAccountRepository accounts, ISystemLogRepository logs,
    IPasswordHasher hasher, IUnitOfWork uow, IClock clock) : IAccountService
{
    public const int MaxBulkApprove = 100;

    public Task<PagedResult<ManagedAccountDto>> SearchAsync(AccountSearchCriteria criteria, CancellationToken ct = default)
    {
        if ((criteria.Role is Role role && !Enum.IsDefined(role)) ||
            (criteria.Status is AccountStatus status && !Enum.IsDefined(status)))
        {
            throw new DomainException("Vai trò hoặc trạng thái lọc không hợp lệ.");
        }

        return accounts.SearchAsync(criteria.Role, criteria.Status, Math.Max(1, criteria.Page),
            Math.Clamp(criteria.PageSize, 1, 100), ct);
    }

    public async Task<ManagedAccountDto> GetAsync(int id, CancellationToken ct = default) =>
        ToDto(await FindAsync(id, ct));

    public Task<ManagedAccountDto> CreateAsync(CreateAccountRequest request, int adminId, CancellationToken ct = default)
    {
        var errors = Validate(request);
        if (request.Status == AccountStatus.ChoXacNhan)
            errors[nameof(request.Status)] = "Tài khoản do Admin tạo phải ở trạng thái Hoạt động hoặc Đã khóa.";
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length is < 8 or > 128)
            errors[nameof(request.Password)] = "Mật khẩu phải có từ 8 đến 128 ký tự.";
        EnsureValid(errors);

        var passwordHash = hasher.Hash(request.Password!);

        return uow.ExecuteSerializableAsync(async () =>
        {
            // Tạo đối tượng mới trong mỗi lần chạy: khi lỗi tạm thời được thử lại (NFR-04),
            // đối tượng cũ có thể đã mang Id của lần insert bị rollback.
            var account = new Account
            {
                FullName = request.FullName!.Trim(),
                Email = request.Email!.Trim().ToLowerInvariant(),
                Code = request.Code!.Trim(),
                PasswordHash = passwordHash,
                Role = request.Role!.Value,
                Status = request.Status!.Value,
                ReaderType = request.Role == Role.DocGia ? request.ReaderType : null,
                CreatedAt = clock.Now
            };

            await RequireActiveAdminAsync(adminId, ct);
            await EnsureUniqueAsync(account.Email, account.Code, null, ct);
            await accounts.AddAsync(account, ct);
            // Lấy ID do cơ sở dữ liệu cấp để nhật ký trỏ đúng tài khoản.
            await uow.SaveChangesAsync(ct);
            return await LogAndSaveAsync(account, adminId,
                $"Tạo tài khoản #{account.Id} ({RoleName(account.Role)}, {StatusName(account.Status)})", ct);
        }, ct);
    }

    public Task<ManagedAccountDto> UpdateAsync(
        int id, UpdateAccountRequest request, int adminId, CancellationToken ct = default)
    {
        EnsureValid(Validate(request));
        return uow.ExecuteSerializableAsync(async () =>
        {
            await RequireActiveAdminAsync(adminId, ct);
            var account = await FindAsync(id, ct);
            var role = request.Role!.Value;
            var status = request.Status!.Value;
            EnsureSelfAccess(id, adminId, role, status);
            if (status == AccountStatus.ChoXacNhan && account.Status != AccountStatus.ChoXacNhan)
                throw InvalidField(nameof(request.Status), "Chỉ tài khoản tự đăng ký mới có thể ở trạng thái Chờ xác nhận.");

            var fullName = request.FullName!.Trim();
            var email = request.Email!.Trim().ToLowerInvariant();
            var code = request.Code!.Trim();
            if (account.Email != email || account.Code != code)
                await EnsureUniqueAsync(email, code, id, ct);

            var readerType = role == Role.DocGia ? request.ReaderType ?? account.ReaderType : null;
            var changes = new List<string>();
            if (account.FullName != fullName) changes.Add("họ tên");
            if (account.Email != email) changes.Add("email");
            if (account.Code != code) changes.Add("mã tài khoản");
            if (account.ReaderType != readerType) changes.Add("loại độc giả");
            if (account.Role != role) changes.Add($"vai trò {RoleName(account.Role)} → {RoleName(role)}");
            if (account.Status != status) changes.Add($"trạng thái {StatusName(account.Status)} → {StatusName(status)}");

            if (changes.Count == 0)
                return ToDto(account);

            account.FullName = fullName;
            account.Email = email;
            account.Code = code;
            account.Role = role;
            account.Status = status;
            account.ReaderType = readerType;

            return await LogAndSaveAsync(account, adminId,
                $"Cập nhật tài khoản #{id} ({string.Join(", ", changes)})", ct);
        }, ct);
    }

    public Task<ManagedAccountDto> LockAsync(int id, int adminId, CancellationToken ct = default) =>
        ChangeStatusAsync(id, adminId, AccountStatus.Khoa, "Khóa", null, ct);

    public Task<ManagedAccountDto> UnlockAsync(int id, int adminId, CancellationToken ct = default) =>
        ChangeStatusAsync(id, adminId, AccountStatus.HoatDong, "Mở khóa", AccountStatus.Khoa, ct);

    public Task<ManagedAccountDto> ApproveAsync(int id, int adminId, CancellationToken ct = default) =>
        ChangeStatusAsync(id, adminId, AccountStatus.HoatDong, "Duyệt", AccountStatus.ChoXacNhan, ct);

    public async Task<BulkApproveResult> ApproveManyAsync(
        IReadOnlyCollection<int> ids, int adminId, CancellationToken ct = default)
    {
        await RequireActiveAdminAsync(adminId, ct);
        var distinct = ids.Distinct().ToList();
        if (distinct.Count == 0)
            throw new DomainException("Hãy chọn ít nhất một tài khoản để duyệt.");
        if (distinct.Count > MaxBulkApprove)
            throw new DomainException($"Mỗi lần chỉ duyệt tối đa {MaxBulkApprove} tài khoản.");

        var approved = 0;
        foreach (var id in distinct)
        {
            try
            {
                var before = await accounts.GetByIdAsync(id, ct);
                if (before?.Status != AccountStatus.ChoXacNhan)
                    continue;
                await ApproveAsync(id, adminId, ct);
                approved++;
            }
            catch (DomainException)
            {
                // Tài khoản đổi trạng thái giữa chừng: bỏ qua, các tài khoản còn lại vẫn được duyệt.
            }
        }

        return new BulkApproveResult(approved, distinct.Count - approved);
    }

    private Task<ManagedAccountDto> ChangeStatusAsync(
        int id, int adminId, AccountStatus status, string action, AccountStatus? requiredStatus, CancellationToken ct) =>
        uow.ExecuteSerializableAsync(async () =>
        {
            await RequireActiveAdminAsync(adminId, ct);
            var account = await FindAsync(id, ct);
            EnsureSelfAccess(id, adminId, account.Role, status);

            if (account.Status == status)
                return ToDto(account);
            if (requiredStatus is { } required && account.Status != required)
                throw new DomainException($"Chỉ có thể {action.ToLowerInvariant()} tài khoản ở trạng thái {StatusName(required)}.");

            account.Status = status;
            return await LogAndSaveAsync(account, adminId, $"{action} tài khoản #{id}", ct);
        }, ct);

    private async Task<Account> FindAsync(int id, CancellationToken ct) =>
        await accounts.GetByIdAsync(id, ct) ?? throw new NotFoundException("Không tìm thấy tài khoản.");

    private async Task RequireActiveAdminAsync(int adminId, CancellationToken ct)
    {
        if (await accounts.GetAccessAsync(adminId, ct) is not { Role: Role.Admin, Status: AccountStatus.HoatDong })
            throw new ForbiddenException("Chỉ Admin đang hoạt động mới có quyền quản lý tài khoản.");
    }

    private static void EnsureSelfAccess(int id, int adminId, Role role, AccountStatus status)
    {
        if (id == adminId && status != AccountStatus.HoatDong)
            throw InvalidField(nameof(UpdateAccountRequest.Status), "Không thể tự khóa tài khoản Admin đang đăng nhập.");
        if (id == adminId && role != Role.Admin)
            throw InvalidField(nameof(UpdateAccountRequest.Role), "Không thể tự bỏ vai trò Admin của tài khoản đang đăng nhập.");
    }

    private async Task EnsureUniqueAsync(string email, string code, int? excludedId, CancellationToken ct)
    {
        var (emailTaken, codeTaken) = await accounts.GetLoginConflictsAsync(email, code, excludedId, ct);
        var errors = new Dictionary<string, string>();
        if (emailTaken)
            errors[nameof(UpdateAccountRequest.Email)] = "Email đã được sử dụng bởi tài khoản khác.";
        if (codeTaken)
            errors[nameof(UpdateAccountRequest.Code)] = "MSSV/Mã nhân viên đã được sử dụng bởi tài khoản khác.";
        EnsureValid(errors);
    }

    private async Task<ManagedAccountDto> LogAndSaveAsync(Account account, int adminId, string action, CancellationToken ct)
    {
        await logs.AddAsync(new SystemLog
        {
            AccountId = adminId,
            Action = action,
            RelatedObject = $"Account:{account.Id}",
            Timestamp = clock.Now
        }, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(account);
    }

    private static Dictionary<string, string> Validate(UpdateAccountRequest request)
    {
        var errors = new Dictionary<string, string>();
        var name = request.FullName?.Trim();
        var email = request.Email?.Trim();
        var code = request.Code?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100)
            errors[nameof(request.FullName)] = "Họ tên là bắt buộc và tối đa 100 ký tự.";
        if (string.IsNullOrEmpty(email) || email.Length > 100 || !new EmailAddressAttribute().IsValid(email))
            errors[nameof(request.Email)] = "Email phải đúng định dạng và tối đa 100 ký tự.";
        if (string.IsNullOrEmpty(code) || code.Length > 20)
            errors[nameof(request.Code)] = "MSSV/Mã nhân viên là bắt buộc và tối đa 20 ký tự.";
        if (request.Role is not Role role || !Enum.IsDefined(role))
            errors[nameof(request.Role)] = "Vui lòng chọn vai trò hợp lệ.";
        if (request.Status is not AccountStatus status || !Enum.IsDefined(status))
            errors[nameof(request.Status)] = "Vui lòng chọn trạng thái hợp lệ.";
        if (request.ReaderType is ReaderType type && (!Enum.IsDefined(type) || request.Role != Role.DocGia))
            errors[nameof(request.ReaderType)] = "Loại độc giả chỉ áp dụng cho tài khoản Độc giả.";
        return errors;
    }

    private static void EnsureValid(Dictionary<string, string> errors)
    {
        if (errors.Count > 0)
            throw new AccountValidationException(errors);
    }

    private static AccountValidationException InvalidField(string field, string message) =>
        new(new Dictionary<string, string> { [field] = message });

    private static ManagedAccountDto ToDto(Account account) =>
        new(account.Id, account.FullName, account.Email, account.Code, account.Role,
            account.Status, account.ReaderType, account.CreatedAt);

    private static string RoleName(Role role) => role switch
    {
        Role.DocGia => "Độc giả",
        Role.ThuThu => "Thủ thư",
        _ => "Admin"
    };

    private static string StatusName(AccountStatus status) => status switch
    {
        AccountStatus.ChoXacNhan => "Chờ xác nhận",
        AccountStatus.Khoa => "Đã khóa",
        _ => "Hoạt động"
    };
}
