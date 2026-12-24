using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class OgrenciProfiliConfiguration : IEntityTypeConfiguration<OgrenciProfili>
{
    public void Configure(EntityTypeBuilder<OgrenciProfili> builder)
    {
        builder.ToTable("OgrenciProfilleri", t =>
        {
            t.HasCheckConstraint("CK_OgrenciProfilleri_GirisTuru",
                $"[GirisTuru] IN ({string.Join(", ", Enum.GetValues<GirisTuru>().Select(g => (byte)g))})");
            t.HasCheckConstraint("CK_OgrenciProfilleri_OgretimTuru",
                $"[OgretimTuru] IN ({string.Join(", ", Enum.GetValues<OgretimTuru>().Select(o => (byte)o))})");
            // Biçim uygulamada da doğrulanır (OgrenciProfiliKurallari); bu kısıt son güvencedir.
            t.HasCheckConstraint("CK_OgrenciProfilleri_CepTelefonu",
                "LEN([CepTelefonu]) = 10 AND [CepTelefonu] LIKE '5%' AND [CepTelefonu] NOT LIKE '%[^0-9]%'");
        });

        builder.HasKey(p => p.KullaniciId);

        builder.Property(p => p.CepTelefonu)
            .IsRequired()
            .HasMaxLength(10)
            .IsUnicode(false);

        builder.Property(p => p.GirisTuru).HasConversion<byte>();
        builder.Property(p => p.OgretimTuru).HasConversion<byte>();

        builder.Property(p => p.GuncellenmeZamani)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()");

        // Kullanıcı silinirse profili de silinir; profil kullanıcıdan bağımsız anlam taşımaz.
        builder.HasOne(p => p.Kullanici)
            .WithOne()
            .HasForeignKey<OgrenciProfili>(p => p.KullaniciId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
