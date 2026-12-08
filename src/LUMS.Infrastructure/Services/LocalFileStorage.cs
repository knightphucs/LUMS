using LUMS.Core.Interfaces.Common;
using Microsoft.Extensions.Options;

namespace LUMS.Infrastructure.Services;

public class FileStorageOptions
{
    /// <summary>Thư mục vật lý chứa file tải lên (Web đặt = wwwroot/uploads).</summary>
    public string RootPath { get; set; } = string.Empty;

    /// <summary>Tiền tố URL tương ứng với RootPath (static files phục vụ trực tiếp).</summary>
    public string RequestPath { get; set; } = "/uploads";
}

/// <summary>Lưu file lên ổ đĩa với tên ngẫu nhiên; chỉ xóa được file nằm bên trong RootPath.</summary>
public class LocalFileStorage : IFileStorage
{
    private readonly string _root;
    private readonly string _requestPath;

    public LocalFileStorage(IOptions<FileStorageOptions> options)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.RootPath))
        {
            throw new InvalidOperationException("Chưa cấu hình FileStorageOptions.RootPath.");
        }

        _root = Path.GetFullPath(o.RootPath);
        _requestPath = "/" + o.RequestPath.Trim('/');
    }

    public async Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
    {
        if (folder is not (ImageFolders.Books or ImageFolders.Avatars))
        {
            throw new ArgumentException($"Thư mục lưu không hợp lệ: {folder}", nameof(folder));
        }

        var fileName = Guid.NewGuid().ToString("N") + extension;
        var directory = Path.Combine(_root, folder);
        Directory.CreateDirectory(directory);

        await using (var file = new FileStream(Path.Combine(directory, fileName), FileMode.CreateNew, FileAccess.Write))
        {
            await content.CopyToAsync(file, ct);
        }

        return $"{_requestPath}/{folder}/{fileName}";
    }

    public Task DeleteAsync(string? url, CancellationToken ct = default)
    {
        var path = ResolveInsideRoot(url);
        if (path is not null && File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    /// <summary>Đổi URL đã lưu sang đường dẫn vật lý; null nếu URL không thuộc vùng upload hoặc thoát ra ngoài RootPath.</summary>
    private string? ResolveInsideRoot(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith(_requestPath + "/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var relative = url[(_requestPath.Length + 1)..].Replace('\\', '/');
        var full = Path.GetFullPath(Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar)));
        return full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? full : null;
    }
}
