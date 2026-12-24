using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class TranskriptDersiConfiguration : IEntityTypeConfiguration<TranskriptDersi>
{
    public void Configure(EntityTypeBuilder<TranskriptDersi> builder)
    {
        builder.ToTable("TranskriptDersleri", t =>
        {
            t.HasCheckConstraint("CK_TranskriptDersleri_HarfNotu",
                $"[HarfNotu] IN ({string.Join(", ", Enum.GetValues<HarfNotu>().Select(h => (byte)h))})");
            t.HasCheckConstraint("CK_TranskriptDersleri_Kredi", "[Kredi] >= 0");
            t.HasCheckConstraint("CK_TranskriptDersleri_Akts", "[Akts] IS NULL OR [Akts] >= 0");
            t.HasCheckConstraint("CK_TranskriptDersleri_HaftalikSaat", "[HaftalikSaat] IS NULL OR [HaftalikSaat] >= 1");
        });

        builder.Property(d => d.Kod).IsRequired().HasMaxLength(20);
        builder.Property(d => d.Ad).IsRequired().HasMaxLength(200);
        builder.Property(d => d.Kredi).HasPrecision(5, 2);
        builder.Property(d => d.Akts).HasPrecision(5, 2);
        builder.Property(d => d.HarfNotu).HasConversion<byte>();

        builder.HasOne(d => d.Basvuru)
            .WithMany(b => b.TranskriptDersleri)
            .HasForeignKey(d => d.BasvuruId)
            .OnDelete(DeleteBehavior.Cascade);

        // Başvuru silinince belgeler ve dersler ayrı yollardan silinir; SQL Server aynı tabloya iki kademeli silme yolunu
        // kabul etmediği için burada kademeli işlem yoktur. Belge silinirken bağlantıyı BelgeServisi kaldırır.
        builder.HasOne(d => d.IcerikBelge)
            .WithMany()
            .HasForeignKey(d => d.IcerikBelgeId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
