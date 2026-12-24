using Intibak.Web.Domain;
using Intibak.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class DersKaynakFarkiConfiguration : IEntityTypeConfiguration<DersKaynakFarki>
{
    public void Configure(EntityTypeBuilder<DersKaynakFarki> builder)
    {
        builder.ToTable("DersKaynakFarklari", t =>
        {
            t.HasCheckConstraint("CK_DersKaynakFarklari_Alan",
                $"[Alan] IN ({string.Join(", ", Enum.GetValues<KaynakFarkiAlani>().Select(a => (byte)a))})");
            // Aynı değer fark değildir (MufredatKurallari.KaynakFarkiHatasi).
            t.HasCheckConstraint("CK_DersKaynakFarklari_FarkliDeger", "[EsasDeger] <> [KarsiDeger]");
        });

        builder.Property(f => f.Alan).HasConversion<byte>();
        builder.Property(f => f.EsasKaynak).IsRequired().HasMaxLength(MufredatKurallari.FarkKaynakEnUzun);
        builder.Property(f => f.EsasDeger).IsRequired().HasMaxLength(MufredatKurallari.FarkDegerEnUzun);
        builder.Property(f => f.KarsiKaynak).IsRequired().HasMaxLength(MufredatKurallari.FarkKaynakEnUzun);
        builder.Property(f => f.KarsiDeger).IsRequired().HasMaxLength(MufredatKurallari.FarkDegerEnUzun);
        builder.Property(f => f.Aciklama).HasMaxLength(MufredatKurallari.FarkAciklamaEnUzun);
        builder.Property(f => f.TespitZamani).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");

        // Bir dersin bir alanı için aynı karşı kaynaktan tek fark kaydı olur.
        builder.HasIndex(f => new { f.DersId, f.Alan, f.KarsiKaynak }).IsUnique();

        // Fark, dersin parçasıdır; ders silinince kaydı da silinir.
        builder.HasOne(f => f.Ders)
            .WithMany(d => d.KaynakFarklari)
            .HasForeignKey(f => f.DersId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
