using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Komisyon;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class MuafiyetBasvurusuConfiguration : IEntityTypeConfiguration<MuafiyetBasvurusu>
{
    public void Configure(EntityTypeBuilder<MuafiyetBasvurusu> builder)
    {
        var taslak = (byte)BasvuruDurumu.Taslak;

        builder.ToTable("MuafiyetBasvurulari", t =>
        {
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_Durum",
                $"[Durum] IN ({string.Join(", ", Enum.GetValues<BasvuruDurumu>().Select(d => (byte)d))})");
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_KayitSekli",
                $"[KayitSekli] IS NULL OR [KayitSekli] IN ({string.Join(", ", Enum.GetValues<GirisTuru>().Select(g => (byte)g))})");
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_OgretimTuru",
                $"[OgretimTuru] IS NULL OR [OgretimTuru] IN ({string.Join(", ", Enum.GetValues<OgretimTuru>().Select(o => (byte)o))})");
            // Taslakta dönem ve gönderim zamanı yoktur; gönderilmiş başvuruda dönem, gönderim zamanı ve 1. adım doludur.
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_Gonderim",
                $"([Durum] = {taslak} AND [DonemId] IS NULL AND [GonderilmeZamani] IS NULL) OR " +
                $"([Durum] <> {taslak} AND [DonemId] IS NOT NULL AND [GonderilmeZamani] IS NOT NULL " +
                "AND [GeldigiUniversite] IS NOT NULL AND [GeldigiFakulteProgram] IS NOT NULL " +
                "AND [KayitSekli] IS NOT NULL AND [OgretimTuru] IS NOT NULL AND [TalepTuru] IS NOT NULL)");
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_TalepTuru",
                $"[TalepTuru] IS NULL OR [TalepTuru] IN ({string.Join(", ", Enum.GetValues<MuafiyetTalebiTuru>().Select(m => (byte)m))})");

            // Kararı tamamlanmış sonuç alanları hep birlikte dolu ya da boştur (MuafiyetSiniri hariç: boşsa öğrenci affı).
            // Sonuç yalnızca "Karar hazır" ve sonrasında doludur; karar yeniden açılınca boşaltılır.
            var sonrasi = string.Join(", ", new[] { BasvuruDurumu.KararHazir, BasvuruDurumu.UstYaziHazir, BasvuruDurumu.DekanligaGonderildi }.Select(d => (byte)d));
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_KararSonucu",
                "([KararTamamlanmaZamani] IS NULL AND [KararTamamlayanKullaniciId] IS NULL AND [MuafAkts] IS NULL " +
                "AND [IntibakSinifi] IS NULL AND [SinifElleGirildi] IS NULL AND [IntibakYariyili] IS NULL AND [MuafiyetSiniri] IS NULL " +
                $"AND [Durum] NOT IN ({sonrasi})) OR " +
                "([KararTamamlanmaZamani] IS NOT NULL AND [KararTamamlayanKullaniciId] IS NOT NULL AND [MuafAkts] IS NOT NULL " +
                "AND [IntibakSinifi] IS NOT NULL AND [SinifElleGirildi] IS NOT NULL AND [IntibakYariyili] IS NOT NULL " +
                $"AND [Durum] IN ({sonrasi}))");
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_MuafAkts", "[MuafAkts] IS NULL OR [MuafAkts] >= 0");
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_KararImzalari",
                "[KararImzalari] IS NULL OR ([KararTamamlanmaZamani] IS NOT NULL AND ISJSON([KararImzalari]) = 1)");
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_MuafiyetSiniri", "[MuafiyetSiniri] IS NULL OR [MuafiyetSiniri] > 0");
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_IntibakSinifi",
                $"[IntibakSinifi] IS NULL OR [IntibakSinifi] BETWEEN {IntibakKurallari.EnAzSinif} AND {IntibakKurallari.EnFazlaSinif}");
            // Yarıyıl sınıfın iki yarıyılından biridir (1. sınıf: 1 veya 2).
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_IntibakYariyili",
                "[IntibakYariyili] IS NULL OR [IntibakYariyili] IN ([IntibakSinifi] * 2 - 1, [IntibakSinifi] * 2)");
            // Sınıf yalnızca muaf AKTS 120'yi aşınca elle girilir (Md. 14).
            t.HasCheckConstraint("CK_MuafiyetBasvurulari_SinifElleGirildi",
                $"[SinifElleGirildi] IS NULL OR ([SinifElleGirildi] = 1 AND [MuafAkts] > {IntibakKurallari.UcuncuSinifEnCok}) " +
                $"OR ([SinifElleGirildi] = 0 AND [MuafAkts] <= {IntibakKurallari.UcuncuSinifEnCok})");
        });

        builder.Property(b => b.TalepTuru).HasConversion<byte?>();
        builder.Property(b => b.TalepGerekcesi).HasMaxLength(BasvuruKurallari.GerekceEnUzun);

        builder.Property(b => b.BasvuruNo)
            .IsRequired()
            .HasMaxLength(16)
            .IsUnicode(false);
        builder.HasIndex(b => b.BasvuruNo).IsUnique();

        // Eğitim süresince bir başvuru (Md. 10): öğrenci başına tek kayıt (taslak ya da gönderilmiş).
        builder.HasIndex(b => b.OgrenciKullaniciId).IsUnique();

        builder.Property(b => b.Durum).HasConversion<byte>();
        builder.Property(b => b.KayitSekli).HasConversion<byte?>();
        builder.Property(b => b.OgretimTuru).HasConversion<byte?>();

        builder.Property(b => b.GeldigiUniversite).HasMaxLength(200);
        builder.Property(b => b.GeldigiFakulteProgram).HasMaxLength(200);

        builder.Property(b => b.OlusturulmaZamani).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(b => b.GuncellenmeZamani).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(b => b.GonderilmeZamani).HasColumnType("datetime2");

        // Başvurusu olan kullanıcı veya dönem silinemez; başvurular kendiliğinden silinmez.
        builder.HasOne(b => b.Ogrenci)
            .WithMany()
            .HasForeignKey(b => b.OgrenciKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Donem)
            .WithMany(d => d.Basvurular)
            .HasForeignKey(b => b.DonemId)
            .OnDelete(DeleteBehavior.Restrict);

        // ---- Komisyon değerlendirmesi (B6.4) ----

        // Başvurunun bağlı olduğu müfredat silinemez (Md. 27).
        builder.HasOne(b => b.Mufredat)
            .WithMany()
            .HasForeignKey(b => b.MufredatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(b => b.KomisyonNotu).HasMaxLength(KomisyonIslemKurallari.KomisyonNotuEnUzun);
        builder.Property(b => b.MuafAkts).HasPrecision(5, 2);
        builder.Property(b => b.MuafiyetSiniri).HasPrecision(5, 2);
        builder.Property(b => b.KararTamamlanmaZamani).HasColumnType("datetime2");

        builder.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(b => b.KararTamamlayanKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);

        // SQL Server rowversion: her güncellemede değişir; EF, UPDATE'in WHERE koşuluna özgün değeri ekler.
        builder.Property(b => b.SurumDamgasi).IsRowVersion();
    }
}
