namespace LUMS.Core.Interfaces.Services;

public interface IReminderService
{
    /// <summary>
    /// Tạo thông báo nhắc cho khoản mượn sắp đến hạn (trong <see cref="Services.ReminderService.DueSoonDays"/> ngày)
    /// và đã quá hạn; mỗi mốc chỉ nhắc một lần. Trả về số thông báo mới.
    /// </summary>
    Task<int> SendDueRemindersAsync(CancellationToken ct = default);
}
