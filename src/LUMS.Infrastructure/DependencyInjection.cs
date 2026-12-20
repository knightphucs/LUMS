using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Repositories;
using LUMS.Infrastructure.Data;
using LUMS.Infrastructure.Repositories;
using LUMS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LUMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("LumsDb");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Chưa cấu hình ConnectionStrings:LumsDb. Xem README (mục 'Chạy dự án') để cấu hình SQL Server.");
        }

        services.AddDbContext<LumsDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IBookRepository, BookRepository>();
        services.AddScoped<ILoanRepository, LoanRepository>();
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IFavoriteRepository, FavoriteRepository>();
        services.AddScoped<IPolicyRepository, PolicyRepository>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<IFineRepository, FineRepository>();
        services.AddScoped<ISystemLogRepository, SystemLogRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordResetTokenProtector, DataProtectionResetTokenProtector>();
        services.AddSingleton<IBookInventoryExporter, BookInventoryExcelExporter>();
        services.AddSingleton<IReportExporter, ReportExcelExporter>();
        services.AddSingleton<IListExporter, ListExcelExporter>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();

        // RootPath do tầng Web cấu hình (wwwroot/uploads) qua services.Configure<FileStorageOptions>.
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        return services;
    }
}
