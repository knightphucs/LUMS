namespace LUMS.Core.Entities;

/// <summary>Đầu sách yêu thích của một Độc giả (nút "Thêm yêu thích" ở trang chi tiết sách). Mỗi cặp (Độc giả, đầu sách) tối đa một dòng.</summary>
public class FavoriteBook
{
    public int Id { get; set; }

    public int ReaderId { get; set; }
    public Account Reader { get; set; } = null!;

    public int BookTitleId { get; set; }
    public BookTitle BookTitle { get; set; } = null!;

    public DateTime AddedAt { get; set; }
}
