using Intibak.Web.Domain;
using Intibak.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class DersConfiguration : IEntityTypeConfiguration<Ders>
{
    public void Configure(EntityTypeBuilder<Ders> builder)
    {
        builder.ToTable("Dersler", t =>
        {
            t.HasCheckConstraint("CK_Dersler_Kredi_Negatif", "[Kredi] >= 0");
            t.HasCheckConstraint("CK_Dersler_Akts_Negatif", "[Akts] >= 0");
            t.HasCheckConstraint("CK_Dersler_Tur",
                $"[Tur] IN ({(byte)DersTuru.Zorunlu}, {(byte)DersTuru.OrtakZorunlu}, {(byte)DersTuru.Secmeli})");
            t.HasCheckConstraint("CK_Dersler_Yariyil",
                $"[Yariyil] IS NULL OR [Yariyil] BETWEEN {MufredatKurallari.EnAzYariyil} AND {MufredatKurallari.EnFazlaYariyil}");
            t.HasCheckConstraint("CK_Dersler_IcerikDurumu",
                $"[IcerikDurumu] IN ({string.Join(", ", Enum.GetValues<IcerikDurumu>().Select(d => (byte)d))})");
            // MufredatKurallari.IcerikTutarsizligi ile aynı kural: içerik yalnızca mevcut/eksik durumunda dolu; kontrol
            // edilmiş içeriğin (mevcut, eksik, yok) kaynağı ve alınma zamanı dolu; alınmamışta üçü de boş.
            t.HasCheckConstraint("CK_Dersler_IcerikTutarliligi",
                $"([IcerikDurumu] = {(byte)IcerikDurumu.Alinmadi} AND [Icerik] IS NULL AND [IcerikKaynagi] IS NULL AND [IcerikAlinmaZamani] IS NULL) OR " +
                $"([IcerikDurumu] IN ({(byte)IcerikDurumu.Mevcut}, {(byte)IcerikDurumu.Eksik}) AND [Icerik] IS NOT NULL " +
                "AND [IcerikKaynagi] IS NOT NULL AND [IcerikAlinmaZamani] IS NOT NULL) OR " +
                $"([IcerikDurumu] = {(byte)IcerikDurumu.Yok} AND [Icerik] IS NULL " +
                "AND [IcerikKaynagi] IS NOT NULL AND [IcerikAlinmaZamani] IS NOT NULL)");
            // Kaynak adresi olan içeriğin kaynak adı da bulunur (ör. Bologna adresi + "Selçuk Üniversitesi Bologna Bilgi Paketi").
            t.HasCheckConstraint("CK_Dersler_IcerikKaynakAdi", "[IcerikKaynagi] IS NULL OR [IcerikKaynakAdi] IS NOT NULL");
            // Yarıyıl yalnızca seçmeli derste boş olabilir (seçmelinin yarıyılı havuzun seçim kuralından gelir).
            t.HasCheckConstraint("CK_Dersler_Yariyil_SecmeliDisi",
                $"[Tur] = {(byte)DersTuru.Secmeli} OR [Yariyil] IS NOT NULL");
        });

        builder.Property(d => d.Kod)
            .IsRequired()
            .HasMaxLength(16);

        builder.Property(d => d.Ad)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(d => d.Kredi).HasPrecision(5, 2);
        builder.Property(d => d.Akts).HasPrecision(5, 2);

        // Enum'un alt türü byte olduğu için tinyint olarak sayısal saklanır.
        builder.Property(d => d.Tur).HasConversion<byte>();

        builder.Property(d => d.Icerik); // nvarchar(max), boş olabilir

        // Sütun varsayılanı mevcut satırlar için "alınmadı"dır. Sentinel aynı değer: EF, değer zaten "alınmadı" iken
        // veritabanı varsayılanını kullanır; enum'un C# varsayılanı (0) geçerli bir durum olmadığı için karışıklık olmaz.
        builder.Property(d => d.IcerikDurumu)
            .HasConversion<byte>()
            .HasDefaultValue(IcerikDurumu.Alinmadi)
            .HasSentinel(IcerikDurumu.Alinmadi);
        builder.Property(d => d.IcerikKaynagi).HasMaxLength(MufredatKurallari.IcerikKaynagiEnUzun);
        builder.Property(d => d.IcerikKaynakAdi).HasMaxLength(MufredatKurallari.IcerikKaynakAdiEnUzun);
        builder.Property(d => d.IcerikAlinmaZamani).HasColumnType("datetime2");

        builder.HasIndex(d => new { d.MufredatId, d.Kod }).IsUnique();

        // Müfredat ya da dil silinirken bağlı dersler kendiliğinden silinmez; önce dersler kaldırılmalıdır.
        builder.HasOne(d => d.Mufredat)
            .WithMany(m => m.Dersler)
            .HasForeignKey(d => d.MufredatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.OgretimDili)
            .WithMany(o => o.Dersler)
            .HasForeignKey(d => d.OgretimDiliId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
