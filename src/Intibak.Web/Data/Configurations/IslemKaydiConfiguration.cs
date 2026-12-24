using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class IslemKaydiConfiguration : IEntityTypeConfiguration<IslemKaydi>
{
    /// <summary>Değiştirmeyi ve silmeyi reddeden tetikleyiciler; gövdeleri KomisyonDegerlendirmesi migration'ındadır.</summary>
    public const string GuncellemeTetikleyicisi = "TR_IslemKayitlari_Guncellenemez";
    public const string SilmeTetikleyicisi = "TR_IslemKayitlari_Silinemez";

    public void Configure(EntityTypeBuilder<IslemKaydi> builder)
    {
        builder.ToTable("IslemKayitlari", t =>
        {
            t.HasCheckConstraint("CK_IslemKayitlari_Tur",
                $"[Tur] IN ({string.Join(", ", Enum.GetValues<IslemTuru>().Select(i => (byte)i))})");
            t.HasCheckConstraint("CK_IslemKayitlari_Ayrinti", "ISJSON([Ayrinti]) = 1");
            // Tetikleyici olan tabloda EF eklemede OUTPUT kullanamaz; bildirilmezse kayıt eklerken hata alınır.
            t.HasTrigger(GuncellemeTetikleyicisi);
            t.HasTrigger(SilmeTetikleyicisi);
        });

        builder.Property(i => i.Zaman).HasColumnType("datetime2");
        builder.Property(i => i.KullaniciAdi).IsRequired().HasMaxLength(256);
        builder.Property(i => i.Rol).IsRequired().HasMaxLength(64);
        builder.Property(i => i.Tur).HasConversion<byte>();
        builder.Property(i => i.Ayrinti).IsRequired(); // nvarchar(max), JSON

        builder.HasIndex(i => new { i.BasvuruId, i.Zaman });

        // Kayıtlı kullanıcı ve başvuru silinemez; kayıt kendiliğinden silinmez.
        builder.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(i => i.KullaniciId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<MuafiyetBasvurusu>()
            .WithMany()
            .HasForeignKey(i => i.BasvuruId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
