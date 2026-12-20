using System.Security.Claims;
using System.Text.Json.Serialization;
using LUMS.Core;
using LUMS.Core.Interfaces.Common;
using LUMS.Core.Interfaces.Services;
using LUMS.Infrastructure;
using LUMS.Infrastructure.Data;
using LUMS.Infrastructure.Services;
using LUMS.Web.Security;
using LUMS.Web.Swagger;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// FR-02-05: đồ án sử dụng QuestPDF theo giấy phép Community dành cho học tập.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

builder.Services
    .AddCore()
    .AddInfrastructure(builder.Configuration);

// FR-01-05: định kỳ hủy lượt giữ chỗ quá hạn nhận sách và chuyển bản sao cho người đặt kế tiếp.
builder.Services.AddHostedService<LUMS.Web.Background.ReservationHoldExpiryWorker>();

// Nhắc hạn trả: định kỳ tạo thông báo cho khoản mượn sắp đến hạn / đã quá hạn.
builder.Services.AddHostedService<LUMS.Web.Background.LoanReminderWorker>();

// Ảnh bìa / ảnh đại diện lưu ở wwwroot/uploads, phục vụ trực tiếp bằng static files (URL /uploads/...).
builder.Services.Configure<FileStorageOptions>(o =>
{
    o.RootPath = Path.Combine(builder.Environment.WebRootPath, "uploads");
    o.RequestPath = "/uploads";
});

// MVC: Controller (Controllers/) → ViewModel (Models/) → View (Views/).
// Mọi POST đều phải có token CSRF (form tag helper tự sinh; API đọc header X-CSRF-TOKEN).
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "lums.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Forbidden";

        options.Events.OnValidatePrincipal = AuthCookie.ValidateAccessAsync;

        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = async context =>
        {
            // FR-00-07: đã đăng nhập nhưng sai vai trò → ghi "Truy cập trái phép" vào Nhật ký hệ thống (cả trang web lẫn /api).
            await LogUnauthorizedAccessAsync(context);

            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            context.Response.Redirect(context.RedirectUri);
        };
    });

builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "ULMS API",
        Version = "v1",
        Description = "REST API Hệ thống Quản lý Thư viện Đại học (demo). " +
                      "Các API cần đăng nhập dùng chung cookie với website: gọi POST /api/auth/login (hoặc đăng nhập ở trang /Account/Login) trước. " +
                      "Mỗi API ghi rõ vai trò được phép gọi (Độc giả / Thủ thư / Admin); Admin dùng được cả API của Thủ thư."
    });

    options.AddSecurityDefinition(AuthorizeOperationFilter.CookieScheme, new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        In = Microsoft.OpenApi.Models.ParameterLocation.Cookie,
        Name = "lums.auth",
        Description = "Cookie phiên, trình duyệt tự gửi sau khi đăng nhập."
    });
    options.OperationFilter<AuthorizeOperationFilter>();

    var xmlDoc = Path.Combine(AppContext.BaseDirectory, $"{typeof(Program).Assembly.GetName().Name}.xml");
    if (File.Exists(xmlDoc))
    {
        options.IncludeXmlComments(xmlDoc);
    }
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/Error", "?code={0}"));

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();

// FR-00-06: trang cần đăng nhập (hoặc trang trả về khi đã đăng nhập) không được lưu vào cache trình duyệt,
// để sau khi đăng xuất bấm Back không còn thấy lại dữ liệu cũ (no-store cũng chặn back/forward cache).
app.Use(async (context, next) =>
{
    var requiresAuth = context.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is not null;
    if (requiresAuth || context.User.Identity?.IsAuthenticated == true)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
            headers.Pragma = "no-cache";
            headers.Expires = "0";
            return Task.CompletedTask;
        });
    }

    await next();
});

app.UseAuthorization();

app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method) && !context.Request.Path.StartsWithSegments("/api"))
    {
        CsrfCookie.Issue(context);
    }

    await next();
});

// Swagger chỉ dành cho nhóm phát triển: chỉ bật ở môi trường Development.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "ULMS API v1");
        options.DocumentTitle = "ULMS API";
        options.UseRequestInterceptor(
            "(req) => { const m = document.cookie.match(/XSRF-TOKEN=([^;]+)/); " +
            "if (m) { req.headers['X-CSRF-TOKEN'] = decodeURIComponent(m[1]); } return req; }");
    });
}

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

if (app.Configuration.GetValue<bool>("Database:AutoCreateAndSeed"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<LumsDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(
        db,
        scope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
        scope.ServiceProvider.GetRequiredService<IClock>());
}

app.Run();

// Lỗi khi ghi log không được làm hỏng trang 403: chỉ ghi cảnh báo rồi trả 403 như bình thường.
static async Task LogUnauthorizedAccessAsync(RedirectContext<CookieAuthenticationOptions> context)
{
    var http = context.HttpContext;
    if (!int.TryParse(http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var accountId))
    {
        return;
    }

    var path = $"{http.Request.PathBase}{http.Request.Path}{http.Request.QueryString}";
    try
    {
        await http.RequestServices.GetRequiredService<IAccessLogService>()
            .LogUnauthorizedAccessAsync(accountId, path, http.RequestAborted);
    }
    catch (Exception ex)
    {
        http.RequestServices.GetRequiredService<ILogger<Program>>()
            .LogWarning(ex, "Không ghi được nhật ký truy cập trái phép cho tài khoản {AccountId} tại {Path}", accountId, path);
    }
}
