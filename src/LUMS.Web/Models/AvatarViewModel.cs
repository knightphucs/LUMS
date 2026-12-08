namespace LUMS.Web.Models;

/// <summary>Model cho partial _Avatar: có Url thì hiện ảnh, không thì chữ viết tắt của FullName.</summary>
public record AvatarViewModel(string? Url, string FullName, string? CssClass = null);
