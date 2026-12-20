using LUMS.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LUMS.Infrastructure.Data.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("THONG_BAO");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("MaThongBao");
        b.Property(x => x.AccountId).HasColumnName("MaTaiKhoan");
        b.Property(x => x.Type).HasColumnName("LoaiThongBao").HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.Message).HasColumnName("NoiDung").HasMaxLength(Notification.MessageMaxLength).IsRequired();
        b.Property(x => x.Url).HasColumnName("DuongDan").HasMaxLength(Notification.UrlMaxLength).IsUnicode(false);
        b.Property(x => x.CreatedAt).HasColumnName("NgayTao");
        b.Property(x => x.ReadAt).HasColumnName("NgayDoc");
        b.Property(x => x.DedupKey).HasColumnName("KhoaChongTrung").HasMaxLength(Notification.DedupKeyMaxLength).IsUnicode(false);
        b.Ignore(x => x.IsRead);

        b.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AccountId, x.ReadAt, x.CreatedAt });
        // Mỗi (tài khoản, khóa nhắc) tối đa một dòng; thông báo sự kiện (khóa null) không bị ràng buộc.
        b.HasIndex(x => new { x.AccountId, x.DedupKey }).IsUnique().HasFilter("[KhoaChongTrung] IS NOT NULL");
    }
}
