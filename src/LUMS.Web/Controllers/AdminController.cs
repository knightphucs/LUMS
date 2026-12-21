using LUMS.Core.Dtos;
using LUMS.Core.Enums;
using LUMS.Core.Exceptions;
using LUMS.Core.Interfaces.Services;
using LUMS.Web.Models;
using LUMS.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LUMS.Web.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    private const int AccountsPageSize = 10;
    private const int SystemLogPageSize = 20;

    private readonly IDashboardService _dashboard;
    private readonly IPolicyService _policies;
    private readonly IAccountService _accounts;
    private readonly ISystemLogService _systemLog;

    public AdminController(
        IDashboardService dashboard, IPolicyService policies, IAccountService accounts, ISystemLogService systemLog)
    {
        _dashboard = dashboard;
        _policies = policies;
        _accounts = accounts;
        _systemLog = systemLog;
    }

    // GET /Admin/Dashboard
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var data = await _dashboard.GetAsync(ct);
        var model = new DashboardViewModel
        {
            Data = data,
            Policy = new PolicyForm
            {
                MaxLoanDays = data.Policy.MaxLoanDays,
                MaxBooksPerReader = data.Policy.MaxBooksPerReader,
                MaxReservations = data.Policy.MaxReservations,
                FinePerDay = data.Policy.FinePerDay,
                DamageFee = data.Policy.DamageFee,
                LossFee = data.Policy.LossFee
            }
        };
        return View(model);
    }

    // POST /Admin/SavePolicy
    [HttpPost]
    public async Task<IActionResult> SavePolicy(
        [Bind(Prefix = "Policy")] PolicyForm policy,
        CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await _policies.UpdateAsync(
                    new UpdatePolicyRequest(
                        policy.MaxLoanDays!.Value,
                        policy.MaxBooksPerReader!.Value,
                        policy.MaxReservations!.Value,
                        policy.FinePerDay!.Value,
                        policy.DamageFee!.Value,
                        policy.LossFee!.Value),
                    User.GetAccountId(),
                    ct);

                TempData["Flash"] = "Đã lưu cấu hình quy định.";
                return RedirectToAction(nameof(Dashboard));
            }
            catch (PolicyValidationException ex)
            {
                foreach (var error in ex.Errors)
                {
                    ModelState.AddModelError(
                        $"Policy.{error.Key}",
                        error.Value);
                }
            }
            catch (DomainException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }

        var model = new DashboardViewModel
        {
            Data = await _dashboard.GetAsync(ct),
            Policy = policy
        };

        return View(nameof(Dashboard), model);
    }

    // ===================== Quản lý tài khoản (FR-03-01, Wireframe 08) =====================

    // GET /Admin/Accounts?role=&status=&pageNumber=&edit={id}&create=true
    // edit / create mở sẵn hộp thoại Sửa / Tạo mới — Dashboard dùng để dẫn từ dòng tài khoản và nút "+ Tạo mới".
    [HttpGet]
    public async Task<IActionResult> Accounts(
        Role? role, AccountStatus? status, int? edit, bool create, int pageNumber = 1, CancellationToken ct = default)
    {
        UpdateAccountRequest? form = null;
        int? editId = null;
        AccountStatus? editStatus = null;

        if (edit is { } id)
        {
            try
            {
                var account = await _accounts.GetAsync(id, ct);
                form = ToForm(account);
                editId = account.Id;
                editStatus = account.Status;
            }
            catch (NotFoundException ex)
            {
                TempData["Error"] = ex.Message;
            }
        }
        else if (create)
        {
            form = new CreateAccountRequest { Role = Role.DocGia, ReaderType = ReaderType.SinhVien };
        }

        return await AccountsViewAsync(role, status, pageNumber, form, editId, editStatus, ct);
    }

    // GET /Admin/AccountDetails/5?pageNumber= — thông tin và nhật ký hoạt động của một tài khoản
    [HttpGet("/Admin/AccountDetails/{id:int}")]
    public async Task<IActionResult> AccountDetails(int id, int pageNumber = 1, CancellationToken ct = default)
    {
        try
        {
            var account = await _accounts.GetAsync(id, ct);
            var logs = await _systemLog.SearchAsync(new SystemLogCriteria
            {
                AccountId = id,
                Page = pageNumber,
                PageSize = SystemLogPageSize
            }, ct);

            return View(new AccountDetailsViewModel
            {
                Account = account,
                Logs = logs,
                Pager = new PagerViewModel(
                    logs.Page, logs.TotalPages, $"/Admin/AccountDetails/{id}", new Dictionary<string, object?>())
            });
        }
        catch (NotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Accounts));
        }
    }

    // POST /Admin/CreateAccount
    [HttpPost]
    public async Task<IActionResult> CreateAccount(
        CreateAccountRequest request, Role? fRole, AccountStatus? fStatus, int fPage = 1, CancellationToken ct = default)
    {
        try
        {
            var created = await _accounts.CreateAsync(request, User.GetAccountId(), ct);
            TempData["Flash"] = $"Đã tạo tài khoản {created.FullName} ({created.Code}).";
            return RedirectToAccounts(fRole, fStatus, fPage);
        }
        catch (AccountValidationException ex)
        {
            AddFormErrors(ex);
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException or ForbiddenException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }

        // Hiện lại hộp thoại với dữ liệu đã nhập, kèm lỗi dưới từng ô.
        return await AccountsViewAsync(fRole, fStatus, fPage, request, null, null, ct);
    }

    // POST /Admin/UpdateAccount
    [HttpPost]
    public async Task<IActionResult> UpdateAccount(
        int id, UpdateAccountRequest request, Role? fRole, AccountStatus? fStatus, int fPage = 1, CancellationToken ct = default)
    {
        try
        {
            var updated = await _accounts.UpdateAsync(id, request, User.GetAccountId(), ct);
            TempData["Flash"] = $"Đã cập nhật tài khoản {updated.FullName} ({updated.Code}).";
            return RedirectToAccounts(fRole, fStatus, fPage);
        }
        catch (AccountValidationException ex)
        {
            AddFormErrors(ex);
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException or ForbiddenException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }

        AccountStatus? currentStatus = null;
        try
        {
            currentStatus = (await _accounts.GetAsync(id, ct)).Status;
        }
        catch (NotFoundException)
        {
            // Tài khoản không còn: hộp thoại vẫn hiện lỗi đã có.
        }

        return await AccountsViewAsync(fRole, fStatus, fPage, request, id, currentStatus, ct);
    }

    // POST /Admin/LockAccount | UnlockAccount | ApproveAccount
    [HttpPost]
    public Task<IActionResult> LockAccount(
        int id, Role? fRole, AccountStatus? fStatus, int fPage = 1, CancellationToken ct = default) =>
        ChangeAccountAsync(
            () => _accounts.LockAsync(id, User.GetAccountId(), ct), "Đã khóa", fRole, fStatus, fPage);

    [HttpPost]
    public Task<IActionResult> UnlockAccount(
        int id, Role? fRole, AccountStatus? fStatus, int fPage = 1, CancellationToken ct = default) =>
        ChangeAccountAsync(
            () => _accounts.UnlockAsync(id, User.GetAccountId(), ct), "Đã mở khóa", fRole, fStatus, fPage);

    [HttpPost]
    public Task<IActionResult> ApproveAccount(
        int id, Role? fRole, AccountStatus? fStatus, int fPage = 1, CancellationToken ct = default) =>
        ChangeAccountAsync(
            () => _accounts.ApproveAsync(id, User.GetAccountId(), ct), "Đã duyệt", fRole, fStatus, fPage);

    // ===================== Báo cáo hoạt động =====================

    // GET /Admin/Reports?from=&to=  (mặc định 30 ngày gần nhất)
    [HttpGet]
    public async Task<IActionResult> Reports(
        DateOnly? from, DateOnly? to, [FromServices] IReportService reports, CancellationToken ct)
    {
        try
        {
            return View(new ReportViewModel { Report = await reports.GetAsync(from, to, ct) });
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Reports));
        }
    }

    // GET /Admin/ExportReport?from=&to=  — tải báo cáo Excel đúng khoảng ngày đang xem.
    [HttpGet]
    public async Task<IActionResult> ExportReport(
        DateOnly? from, DateOnly? to, [FromServices] IReportService reports, CancellationToken ct)
    {
        try
        {
            var file = await reports.ExportAsync(from, to, ct);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Reports));
        }
    }

    // ===================== Duyệt tài khoản hàng loạt =====================

    // GET /Admin/PendingAccounts — các đăng ký đang chờ duyệt, chọn nhiều dòng rồi duyệt một lượt
    [HttpGet]
    public async Task<IActionResult> PendingAccounts(CancellationToken ct)
    {
        var result = await _accounts.SearchAsync(
            new AccountSearchCriteria { Status = AccountStatus.ChoXacNhan, PageSize = 100 }, ct);
        return View(result);
    }

    // POST /Admin/ApproveAccounts
    [HttpPost]
    public async Task<IActionResult> ApproveAccounts(int[]? ids, CancellationToken ct)
    {
        try
        {
            var result = await _accounts.ApproveManyAsync(ids ?? Array.Empty<int>(), User.GetAccountId(), ct);
            TempData["Flash"] = result.Skipped == 0
                ? $"Đã duyệt {result.Approved} tài khoản."
                : $"Đã duyệt {result.Approved} tài khoản; bỏ qua {result.Skipped} tài khoản không còn ở trạng thái chờ duyệt.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(PendingAccounts));
    }

    // ===================== Nhật ký hệ thống (FR-03-04) =====================

    // GET /Admin/ExportSystemLog?from=&to=&keyword= — xuất đúng bộ lọc đang xem
    [HttpGet]
    public async Task<IActionResult> ExportSystemLog(
        DateOnly? from, DateOnly? to, string? keyword, [FromServices] IExportService exports, CancellationToken ct)
    {
        try
        {
            var file = await exports.ExportSystemLogAsync(
                new SystemLogCriteria { From = from, To = to, Keyword = keyword }, ct);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(SystemLog));
        }
    }


    // GET /Admin/SystemLog?from=&to=&keyword=&pageNumber=
    [HttpGet]
    public async Task<IActionResult> SystemLog(
        DateOnly? from, DateOnly? to, string? keyword, int pageNumber = 1, CancellationToken ct = default)
    {
        try
        {
            var result = await _systemLog.SearchAsync(new SystemLogCriteria
            {
                From = from,
                To = to,
                Keyword = keyword,
                Page = pageNumber,
                PageSize = SystemLogPageSize
            }, ct);

            return View(new SystemLogViewModel
            {
                From = from,
                To = to,
                Keyword = keyword?.Trim(),
                Result = result,
                Pager = new PagerViewModel(
                    result.Page,
                    result.TotalPages,
                    "/Admin/SystemLog",
                    new Dictionary<string, object?>
                    {
                        ["from"] = from?.ToString("yyyy-MM-dd"),
                        ["to"] = to?.ToString("yyyy-MM-dd"),
                        ["keyword"] = keyword
                    })
            });
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(SystemLog));
        }
    }

    // ---------------------------------------------------------------------------------------

    private async Task<IActionResult> ChangeAccountAsync(
        Func<Task<ManagedAccountDto>> action, string done, Role? fRole, AccountStatus? fStatus, int fPage)
    {
        try
        {
            var account = await action();
            TempData["Flash"] = $"{done} tài khoản {account.FullName} ({account.Code}).";
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException or ForbiddenException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAccounts(fRole, fStatus, fPage);
    }

    private RedirectToActionResult RedirectToAccounts(Role? role, AccountStatus? status, int page) =>
        RedirectToAction(nameof(Accounts), new { role, status, pageNumber = page > 1 ? page : (int?)null });

    private async Task<IActionResult> AccountsViewAsync(
        Role? role, AccountStatus? status, int pageNumber,
        UpdateAccountRequest? form, int? editId, AccountStatus? editStatus, CancellationToken ct)
    {
        var result = await _accounts.SearchAsync(new AccountSearchCriteria
        {
            Role = role,
            Status = status,
            Page = pageNumber,
            PageSize = AccountsPageSize
        }, ct);

        return View(nameof(Accounts), new AccountsViewModel
        {
            Result = result,
            Role = role,
            Status = status,
            Form = form,
            EditId = editId,
            EditCurrentStatus = editStatus,
            CurrentAccountId = User.GetAccountId(),
            Pager = new PagerViewModel(
                result.Page,
                result.TotalPages,
                "/Admin/Accounts",
                new Dictionary<string, object?> { ["role"] = role, ["status"] = status })
        });
    }

    private void AddFormErrors(AccountValidationException ex)
    {
        foreach (var error in ex.Errors)
        {
            ModelState.AddModelError(error.Key, error.Value);
        }
    }

    private static UpdateAccountRequest ToForm(ManagedAccountDto account) => new()
    {
        FullName = account.FullName,
        Email = account.Email,
        Code = account.Code,
        Role = account.Role,
        Status = account.Status,
        ReaderType = account.ReaderType
    };
}
