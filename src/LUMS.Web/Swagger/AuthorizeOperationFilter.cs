using LUMS.Core.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace LUMS.Web.Swagger;

/// <summary>
/// Đánh dấu ổ khóa cho các API cần đăng nhập, ghi rõ vai trò được phép gọi và thêm sẵn phản hồi 401/403.
/// </summary>
public sealed class AuthorizeOperationFilter : IOperationFilter
{
    public const string CookieScheme = "cookieAuth";

    private static readonly Dictionary<string, string> RoleLabels = new()
    {
        [nameof(Role.DocGia)] = "DocGia (Độc giả)",
        [nameof(Role.ThuThu)] = "ThuThu (Thủ thư)",
        [nameof(Role.Admin)] = "Admin (Quản trị viên)"
    };

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        var authorize = metadata.OfType<IAuthorizeData>().ToList();
        if (authorize.Count == 0)
        {
            return;
        }

        // Nhiều [Authorize] chồng nhau thì phải thỏa tất cả → giao các tập vai trò; không ràng buộc vai trò = mọi người đã đăng nhập.
        var roleSets = authorize
            .Where(a => !string.IsNullOrWhiteSpace(a.Roles))
            .Select(a => a.Roles!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToList();
        var roles = roleSets.Count == 0
            ? Array.Empty<string>()
            : roleSets.Aggregate((a, b) => a.Intersect(b).ToArray());

        var requirement = new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = CookieScheme } }] =
                Array.Empty<string>()
        };
        operation.Security.Add(requirement);

        var who = roles.Length == 0
            ? "mọi tài khoản đã đăng nhập"
            : string.Join(", ", roles.Select(r => RoleLabels.GetValueOrDefault(r, r)));
        operation.Description = $"{operation.Description}{(string.IsNullOrEmpty(operation.Description) ? "" : "\n\n")}**Vai trò được phép:** {who}.";

        operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Chưa đăng nhập." });
        if (roles.Length > 0)
        {
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Đã đăng nhập nhưng sai vai trò." });
        }
    }
}
