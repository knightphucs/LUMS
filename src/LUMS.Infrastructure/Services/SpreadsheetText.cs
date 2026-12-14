namespace LUMS.Infrastructure.Services;

/// <summary>Chống formula injection khi ghi dữ liệu người dùng vào bảng tính (Chuyên đề 5, FR-02-05).</summary>
public static class SpreadsheetText
{
    private static readonly char[] DangerousStarts = { '=', '+', '-', '@', '\t', '\r', '\n' };

    /// <summary>Ô bắt đầu bằng = + - @ (hoặc tab/xuống dòng) được thêm dấu nháy đơn để Excel coi là văn bản, không thực thi.</summary>
    public static string Neutralize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.IndexOfAny(DangerousStarts) == 0 ? "'" + value : value;
    }
}
