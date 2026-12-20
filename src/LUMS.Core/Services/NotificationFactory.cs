using LUMS.Core.Entities;
using LUMS.Core.Enums;
using LUMS.Core.Interfaces.Repositories;

namespace LUMS.Core.Services;

/// <summary>Dựng thông báo (chưa lưu) và các URL đích dùng chung cho mọi nơi phát sinh thông báo.</summary>
public static class NotificationFactory
{
    public const string LoansUrl = "/Reader/MyLoans";
    public const string ReservationsUrl = "/Reader/Reservations";

    public static Notification Create(
        int accountId, NotificationType type, string message, string? url, DateTime now, string? dedupKey = null) => new()
    {
        AccountId = accountId,
        Type = type,
        Message = message.Length > Notification.MessageMaxLength ? message[..Notification.MessageMaxLength] : message,
        Url = url,
        CreatedAt = now,
        DedupKey = dedupKey
    };

    /// <summary>
    /// Gửi một thông báo cho mọi tài khoản đang hoạt động thuộc các vai trò (nhân viên). Có <paramref name="dedupKey"/> thì
    /// mỗi tài khoản chỉ nhận một lần; <paramref name="excludeAccountId"/> bỏ qua người vừa thực hiện thao tác. Trả về số người nhận.
    /// </summary>
    public static async Task<int> AddForRolesAsync(
        IAccountRepository accounts, INotificationRepository notifications, IReadOnlyCollection<Role> roles,
        NotificationType type, string message, string? url, DateTime now,
        string? dedupKey = null, int? excludeAccountId = null, CancellationToken ct = default)
    {
        var sent = 0;
        foreach (var id in await accounts.GetActiveIdsByRolesAsync(roles, ct))
        {
            if (id == excludeAccountId || (dedupKey is not null && await notifications.ExistsAsync(id, dedupKey, ct)))
            {
                continue;
            }

            await notifications.AddAsync(Create(id, type, message, url, now, dedupKey), ct);
            sent++;
        }

        return sent;
    }

    public static readonly IReadOnlyCollection<Role> StaffRoles = new[] { Role.ThuThu, Role.Admin };
    public static readonly IReadOnlyCollection<Role> AdminRoles = new[] { Role.Admin };

    public static string Money(decimal amount) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:N0}", amount).Replace(',', '.') + "đ";
}
