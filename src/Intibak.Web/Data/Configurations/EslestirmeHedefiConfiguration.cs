using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class EslestirmeHedefiConfiguration : IEntityTypeConfiguration<EslestirmeHedefi>
{
    /// <summary>Migration'da elle yazılan, EF modelinde bulunmayan yabancı anahtar ve indeks (K14; aşağıdaki açıklama).</summary>
    public const string BasvuruMufredatiFk = "FK_EslestirmeHedefleri_MuafiyetBasvurulari_BasvuruMufredati";
    public const string BasvuruMufredatiIndeksi = "UX_MuafiyetBasvurulari_Id_MufredatId";

    public void Configure(EntityTypeBuilder<EslestirmeHedefi> builder)
    {
        builder.ToTable("EslestirmeHedefleri");
        builder.HasKey(h => new { h.EslestirmeId, h.DersId });

        // Hedef satırı, eşleştirmesiyle aynı başvuruya aittir; eşleştirme silinince hedef satırları da silinir.
        builder.HasOne(h => h.Eslestirme)
            .WithMany(e => e.Hedefler)
            .HasForeignKey(h => new { h.BasvuruId, h.EslestirmeId })
            .HasPrincipalKey(e => new { e.BasvuruId, e.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // Hedef ders, satırdaki müfredata aittir: (MufredatId, DersId) → Dersler (MufredatId, Id).
        builder.HasOne(h => h.Ders)
            .WithMany()
            .HasForeignKey(h => new { h.MufredatId, h.DersId })
            .HasPrincipalKey(d => new { d.MufredatId, d.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Satırdaki müfredatın başvurunun müfredatı olması: (BasvuruId, MufredatId) → MuafiyetBasvurulari (Id, MufredatId).
        // Fluent API ile kurulamaz: HasPrincipalKey (Id, MufredatId) üzerinde alternatif anahtar oluşturur ve EF anahtar
        // özelliğini zorunlu yapar; MuafiyetBasvurulari.MufredatId NOT NULL olur (taslaklar ve müfredatsız eski başvuru
        // bozulur). Bu yüzden indeks ve yabancı anahtar KomisyonDegerlendirmesi migration'ında elle yazılmıştır; EF modeli
        // bu ilişkiyi bilmez. Yan etkisi: hedefi olan başvurunun MufredatId'si veritabanında değiştirilemez.

        // Bir bölüm dersi başvuruda yalnızca bir eşleştirmede kullanılır.
        builder.HasIndex(h => new { h.BasvuruId, h.DersId })
            .IsUnique()
            .HasDatabaseName("UX_EslestirmeHedefleri_Ders");
    }
}
