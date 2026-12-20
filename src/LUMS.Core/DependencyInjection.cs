using LUMS.Core.Interfaces.Services;
using LUMS.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LUMS.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddCore(this IServiceCollection services)
    {
        services.AddScoped<IBookService, BookService>();
        services.AddScoped<ILoanService, LoanService>();
        services.AddScoped<IReservationService, ReservationService>();
        services.AddScoped<IFavoriteService, FavoriteService>();
        services.AddScoped<IRecommendationService, RecommendationService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IPolicyService, PolicyService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IAccessLogService, AccessLogService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IFineService, FineService>();
        services.AddScoped<ISystemLogService, SystemLogService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IInventoryExportService, InventoryExportService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IReminderService, ReminderService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IStaffTaskService, StaffTaskService>();
        services.AddScoped<IExportService, ExportService>();

        return services;
    }
}
