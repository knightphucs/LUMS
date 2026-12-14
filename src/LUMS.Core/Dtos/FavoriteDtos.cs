namespace LUMS.Core.Dtos;

/// <summary>Một đầu sách trong danh sách yêu thích của Độc giả.</summary>
public record FavoriteDto(
    int BookTitleId,
    string Title,
    string Author,
    string Category,
    string? CoverImage,
    DateTime AddedAt);
