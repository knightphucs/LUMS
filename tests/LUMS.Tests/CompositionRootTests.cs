using LUMS.Core;
using LUMS.Core.Interfaces.Services;
using LUMS.Infrastructure;
using LUMS.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace LUMS.Tests;

/// <summary>Mọi service nghiệp vụ phải dựng được từ DI (bắt lỗi quên đăng ký sau khi đổi constructor).</summary>
public class CompositionRootTests
{
    [Theory]
    [InlineData(typeof(IAuthService))]
    [InlineData(typeof(IBookService))]
    [InlineData(typeof(ILoanService))]
    [InlineData(typeof(IReservationService))]
    [InlineData(typeof(IFineService))]
    [InlineData(typeof(INotificationService))]
    [InlineData(typeof(IReminderService))]
    [InlineData(typeof(IReportService))]
    [InlineData(typeof(IStaffTaskService))]
    [InlineData(typeof(IExportService))]
    [InlineData(typeof(IDashboardService))]
    public void Service_CanBeResolved(Type serviceType)
    {
        var config = new StubConfiguration(
            "Server=localhost;Database=Unused;Trusted_Connection=True;TrustServerCertificate=True");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.Configure<FileStorageOptions>(o =>
        {
            o.RootPath = Path.Combine(Path.GetTempPath(), "lums-di-test");
            o.RequestPath = "/uploads";
        });
        services.AddCore().AddInfrastructure(config);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false });
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService(serviceType));
    }

    /// <summary>Cấu hình tối thiểu chỉ có ConnectionStrings:LumsDb (tránh thêm gói Configuration vào dự án test).</summary>
    private sealed class StubConfiguration : IConfiguration, IConfigurationSection
    {
        private readonly string _connectionString;
        private readonly string _path;

        public StubConfiguration(string connectionString, string path = "") =>
            (_connectionString, _path) = (connectionString, path);

        public string? this[string key]
        {
            get => _path == "ConnectionStrings" && key == "LumsDb" ? _connectionString : null;
            set { }
        }

        public string Key => _path;
        public string Path => _path;
        public string? Value { get => null; set { } }
        public IConfigurationSection GetSection(string key) => new StubConfiguration(_connectionString, key);
        public IEnumerable<IConfigurationSection> GetChildren() => Enumerable.Empty<IConfigurationSection>();
        public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);
    }
}
