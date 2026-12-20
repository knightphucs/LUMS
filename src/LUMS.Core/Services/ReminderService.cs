using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Core.Interfaces.Services;

namespace LUMS.Core.Services;

/// <summary>Nhắc hạn trả sách: sắp đến hạn và đã quá hạn. Mỗi khoản mượn chỉ nhắc một lần cho mỗi mốc.</summary>
public class ReminderService : IReminderService
{
    /// <summary>Nhắc khi còn tối đa chừng này ngày nữa đến hạn trả.</summary>
    public const int DueSoonDays = 2;

    private readonly ILoanRepository _loans;
    private readonly INotificationRepository _notifications;
    private readonly IPolicyRepository _policies;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAccountRepository _accounts;

    public ReminderService(
        ILoanRepository loans, INotificationRepository notifications, IPolicyRepository policies,
        IUnitOfWork uow, IClock clock, IAccountRepository accounts)
    {
        _accounts = accounts;
        _loans = loans;
        _notifications = notifications;
        _policies = policies;
        _uow = uow;
        _clock = clock;
    }

    public async Task<int> SendDueRemindersAsync(CancellationToken ct = default)
    {
        var today = _clock.Today;
        var now = _clock.Now;
        var policy = await _policies.GetCurrentAsync(ct) ?? PolicyConfiguration.Default;
        var loans = await _loans.GetOpenDueByAsync(today.AddDays(DueSoonDays), ct);

        var created = 0;
        foreach (var loan in loans)
        {
            var title = loan.Copy.BookTitle.Title;
            var overdueDays = loan.GetOverdueDays(today);

            NotificationType type;
            string key;
            string message;
            if (overdueDays > 0)
            {
                type = NotificationType.QuaHan;
                key = $"overdue:{loan.Id}";
                message = $"Sách \"{title}\" đã quá hạn {overdueDays} ngày (hạn trả {loan.DueDate:dd/MM/yyyy}). " +
                          $"Phạt tạm tính {NotificationFactory.Money(overdueDays * policy.FinePerDay)}; vui lòng trả sách sớm.";
            }
            else
            {
                var left = loan.DueDate.DayNumber - today.DayNumber;
                type = NotificationType.SapDenHan;
                key = $"due:{loan.Id}:{loan.DueDate:yyyyMMdd}";
                var when = left switch
                {
                    0 => "hôm nay",
                    1 => "ngày mai",
                    _ => $"ngày {loan.DueDate:dd/MM/yyyy}"
                };
                message = $"Sách \"{title}\" đến hạn trả {when}. Bạn có thể gia hạn nếu chưa có người đặt trước.";
            }

            if (await _notifications.ExistsAsync(loan.ReaderId, key, ct))
            {
                continue;
            }

            await _notifications.AddAsync(
                NotificationFactory.Create(loan.ReaderId, type, message, NotificationFactory.LoansUrl, now, key), ct);
            created++;
        }

        // Tổng hợp quá hạn mỗi ngày cho Thủ thư và Admin (một thông báo mỗi ngày cho mỗi người).
        var overdueTotal = await _loans.CountOverdueAsync(today, ct);
        if (overdueTotal > 0)
        {
            created += await NotificationFactory.AddForRolesAsync(
                _accounts, _notifications, NotificationFactory.StaffRoles, NotificationType.TongHopQuaHan,
                $"Hiện có {overdueTotal} khoản mượn quá hạn chưa trả. Xem danh sách để nhắc Độc giả.",
                "/Staff/Loans?status=QuaHan", now, $"staff-overdue:{today:yyyyMMdd}", ct: ct);
        }

        if (created > 0)
        {
            await _uow.SaveChangesAsync(ct);
        }

        return created;
    }
}
