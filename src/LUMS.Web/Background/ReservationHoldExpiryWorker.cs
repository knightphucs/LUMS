using LUMS.Core.Interfaces.Services;

namespace LUMS.Web.Background;

/// <summary>
/// Định kỳ hủy các lượt đặt trước đã "Sẵn sàng nhận sách" nhưng quá hạn giữ chỗ (<c>Reservation.HoldDays</c>),
/// rồi chuyển bản sao cho người đặt kế tiếp. Thủ thư vẫn có thể chạy tay bằng nút "Giải phóng giữ chỗ quá hạn"
/// ở /Staff/Loans.
/// </summary>
public class ReservationHoldExpiryWorker : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ReservationHoldExpiryWorker> _logger;

    public ReservationHoldExpiryWorker(IServiceScopeFactory scopes, ILogger<ReservationHoldExpiryWorker> logger)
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
                await RunOnceAsync();
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Ứng dụng đang tắt.
        }
    }

    private async Task RunOnceAsync()
    {
        try
        {
            // Service là scoped (dùng DbContext) nên mỗi lượt chạy mở một scope riêng.
            using var scope = _scopes.CreateScope();
            var reservations = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var expired = await reservations.ExpireOverdueHoldsAsync();
            if (expired > 0)
            {
                _logger.LogInformation("Đã hủy {Count} lượt giữ chỗ quá hạn.", expired);
            }
        }
        catch (Exception ex)
        {
            // Một lượt lỗi không được làm chết worker; lượt sau sẽ thử lại.
            _logger.LogError(ex, "Không thể hủy giữ chỗ quá hạn.");
        }
    }
}
