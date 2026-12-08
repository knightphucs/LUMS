using LUMS.Core.Interfaces.Common;

namespace LUMS.Tests.Fakes;

public sealed class FakeFileStorage : IFileStorage
{
    public List<string> Saved { get; } = new();
    public List<string> Deleted { get; } = new();

    /// <summary>URL các file đang "tồn tại" (đã lưu mà chưa xóa, cộng các file seed sẵn).</summary>
    public HashSet<string> Files { get; } = new();

    public Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
    {
        var url = $"/uploads/{folder}/fake{Saved.Count + 1}{extension}";
        Saved.Add(url);
        Files.Add(url);
        return Task.FromResult(url);
    }

    public Task DeleteAsync(string? url, CancellationToken ct = default)
    {
        if (url is not null)
        {
            Deleted.Add(url);
            Files.Remove(url);
        }

        return Task.CompletedTask;
    }
}
