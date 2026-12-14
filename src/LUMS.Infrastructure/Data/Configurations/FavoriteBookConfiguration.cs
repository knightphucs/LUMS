using LUMS.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LUMS.Infrastructure.Data.Configurations;

public class FavoriteBookConfiguration : IEntityTypeConfiguration<FavoriteBook>
{
    public void Configure(EntityTypeBuilder<FavoriteBook> b)
    {
        b.ToTable("YEU_THICH");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("MaYeuThich");
        b.Property(x => x.ReaderId).HasColumnName("MaDocGia");
        b.Property(x => x.BookTitleId).HasColumnName("MaDauSach");
        b.Property(x => x.AddedAt).HasColumnName("NgayThem");

        // Mỗi Độc giả chỉ yêu thích một đầu sách một lần.
        b.HasIndex(x => new { x.ReaderId, x.BookTitleId }).IsUnique();

        b.HasOne(x => x.Reader).WithMany().HasForeignKey(x => x.ReaderId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.BookTitle).WithMany().HasForeignKey(x => x.BookTitleId).OnDelete(DeleteBehavior.Restrict);
    }
}
