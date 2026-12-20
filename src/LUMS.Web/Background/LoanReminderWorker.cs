using LUMS.Core.Interfaces.Services;

namespace LUMS.Web.Background;

/// <summary>
/// Định kỳ tạo thông báo nhắc hạn trả cho khoản mượn sắp đến hạn và đã quá hạn. Mỗi mốc chỉ nhắc một lần
/// (khóa chống trùng ở bảng thông báo) nên chạy dày cũng không gửi lặp.
/// </summary>
public class LoanReminderWorker : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<LoanReminderWorker> _logger;

    public LoanReminderWorker(IServiceScopeFactory scopes, ILogger<LoanReminderWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstDelay, stoppingToken);

            using var timer = new PeriodicTimer(Interval);
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Ứng dụng đang tắt.
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var reminders = scope.ServiceProvider.GetRequiredService<IReminderService>();
            var sent = await reminders.SendDueRemindersAsync(ct);
            if (sent > 0)
            {
                _logger.LogInformation("Đã tạo {Count} thông báo nhắc hạn trả.", sent);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Một lượt lỗi không được làm chết worker; lượt sau sẽ thử lại.
            _logger.LogError(ex, "Không thể tạo thông báo nhắc hạn trả.");
        }
    }
}
