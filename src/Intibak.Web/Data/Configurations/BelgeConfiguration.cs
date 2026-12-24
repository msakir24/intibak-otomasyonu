using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class BelgeConfiguration : IEntityTypeConfiguration<Belge>
{
    public void Configure(EntityTypeBuilder<Belge> builder)
    {
        builder.ToTable("Belgeler", t =>
        {
            t.HasCheckConstraint("CK_Belgeler_Tur",
                $"[Tur] IN ({string.Join(", ", Enum.GetValues<BelgeTuru>().Select(b => (byte)b))})");
            t.HasCheckConstraint("CK_Belgeler_KontrolDurumu",
                $"[KontrolDurumu] IN ({string.Join(", ", Enum.GetValues<BelgeKontrolDurumu>().Select(b => (byte)b))})");
            t.HasCheckConstraint("CK_Belgeler_Boyut", "[Boyut] > 0");
            t.HasCheckConstraint("CK_Belgeler_Sha256", "LEN([Sha256]) = 64");
        });

        builder.Property(b => b.Tur).HasConversion<byte>();
        builder.Property(b => b.KontrolDurumu).HasConversion<byte>();

        builder.Property(b => b.OrijinalAd).IsRequired().HasMaxLength(255);
        builder.Property(b => b.DepoAdi).IsRequired().HasMaxLength(64).IsUnicode(false);
        builder.HasIndex(b => b.DepoAdi).IsUnique();
        builder.Property(b => b.Sha256).IsRequired().HasMaxLength(64).IsFixedLength().IsUnicode(false);
        builder.Property(b => b.KontrolNotu).HasMaxLength(500);
        builder.Property(b => b.YuklenmeZamani).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");

        // Taslak silinince belge kayıtları da silinir (diskteki dosyaları servis siler). Gönderilmiş başvuru silinemez.
        builder.HasOne(b => b.Basvuru)
            .WithMany(b => b.Belgeler)
            .HasForeignKey(b => b.BasvuruId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
