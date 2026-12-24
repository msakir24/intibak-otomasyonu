using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

/// <summary>CHECK metinlerinde enum'un tanımlı sayısal değerleri ("1, 2, 3").</summary>
// CHECK yazımında dikkat: SQL Server sonucu UNKNOWN olan satırı kabul eder; boş olabilen sütunda IS NOT NULL açıkça yazılır.
internal static class EnumDegerleri
{
    public static string Listele<T>() where T : struct, Enum =>
        string.Join(", ", Enum.GetValues<T>().Select(d => Convert.ToByte(d)));
}

public class YazOkuluDonemiConfiguration : IEntityTypeConfiguration<YazOkuluDonemi>
{
    public void Configure(EntityTypeBuilder<YazOkuluDonemi> builder)
    {
        builder.ToTable("YazOkuluDonemleri", t =>
        {
            // Yıl başvuru numarasına dört haneyle girer.
            t.HasCheckConstraint("CK_YazOkuluDonemleri_Yil", "[Yil] BETWEEN 1000 AND 9999");
            t.HasCheckConstraint("CK_YazOkuluDonemleri_Acik",
                "([Acik] = 1 AND [KapanmaZamani] IS NULL) OR ([Acik] = 0 AND [KapanmaZamani] IS NOT NULL)");
            // Yayınlanan dönem kapalıdır ve yayınlayanı bellidir.
            t.HasCheckConstraint("CK_YazOkuluDonemleri_Yayin",
                "([SonucYayinlanmaZamani] IS NULL AND [YayinlayanKullaniciId] IS NULL) OR " +
                "([SonucYayinlanmaZamani] IS NOT NULL AND [YayinlayanKullaniciId] IS NOT NULL AND [Acik] = 0)");
        });

        builder.HasIndex(d => d.Yil).IsUnique();
        // Aynı anda en fazla bir açık dönem (UX_Mufredatlar_TekGecerli deseni).
        builder.HasIndex(d => d.Acik).IsUnique().HasFilter("[Acik] = 1").HasDatabaseName("UX_YazOkuluDonemleri_TekAcik");

        builder.Property(d => d.AcilmaZamani).HasColumnType("datetime2");
        builder.Property(d => d.KapanmaZamani).HasColumnType("datetime2");
        builder.Property(d => d.SonucYayinlanmaZamani).HasColumnType("datetime2");
        builder.Property(d => d.SurumDamgasi).IsRowVersion();

        builder.HasOne<Kullanici>().WithMany().HasForeignKey(d => d.YayinlayanKullaniciId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class YazOkuluNoSayaciConfiguration : IEntityTypeConfiguration<YazOkuluNoSayaci>
{
    public void Configure(EntityTypeBuilder<YazOkuluNoSayaci> builder)
    {
        builder.ToTable("YazOkuluNoSayaclari", t => t.HasCheckConstraint("CK_YazOkuluNoSayaclari_SonSira", "[SonSira] >= 1"));
        builder.HasKey(s => s.Yil);
        builder.Property(s => s.Yil).ValueGeneratedNever();
    }
}

public class YazOkuluBasvurusuConfiguration : IEntityTypeConfiguration<YazOkuluBasvurusu>
{
    public void Configure(EntityTypeBuilder<YazOkuluBasvurusu> builder)
    {
        var taslak = (byte)YazOkuluBasvuruDurumu.Taslak;

        builder.ToTable("YazOkuluBasvurulari", t =>
        {
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_Durum", $"[Durum] IN ({EnumDegerleri.Listele<YazOkuluBasvuruDurumu>()})");
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_GirisTuru",
                $"[GirisTuru] IS NULL OR [GirisTuru] IN ({EnumDegerleri.Listele<GirisTuru>()})");
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_OgretimTuru",
                $"[OgretimTuru] IS NULL OR [OgretimTuru] IN ({EnumDegerleri.Listele<OgretimTuru>()})");
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_PuanSinavi",
                $"[PuanSinavi] IS NULL OR [PuanSinavi] IN ({EnumDegerleri.Listele<OsymSinavi>()})");
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_StajDurumu",
                $"[StajDurumu] IS NULL OR [StajDurumu] IN ({EnumDegerleri.Listele<StajDurumu>()})");
            // Staj tarihleri yalnızca staj varsa bulunur; bitiş başlangıçtan önce olamaz (Md. 17).
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_StajTarihleri",
                $"(([StajDurumu] IS NOT NULL AND [StajDurumu] = {(byte)StajDurumu.Var}) OR ([StajBaslangic] IS NULL AND [StajBitis] IS NULL)) " +
                "AND ([StajBaslangic] IS NULL OR [StajBitis] IS NULL OR [StajBitis] >= [StajBaslangic])");
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_Gano",
                "([Gano] IS NULL AND [GanoKaynagi] IS NULL AND [GanoCekilmeZamani] IS NULL) OR " +
                "([Gano] IS NOT NULL AND [Gano] BETWEEN 0 AND 4 AND [GanoKaynagi] IS NOT NULL AND [GanoCekilmeZamani] IS NOT NULL)");
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_Beyanlar",
                "([OncekiYazOkuluKredi] IS NULL OR [OncekiYazOkuluKredi] >= 0) AND ([OncekiYazOkuluAkts] IS NULL OR [OncekiYazOkuluAkts] >= 0) " +
                "AND ([SuYazOkuluKredi] IS NULL OR [SuYazOkuluKredi] >= 0) AND ([SuYazOkuluAkts] IS NULL OR [SuYazOkuluAkts] >= 0)");
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_KendiPuan",
                "([KendiTabanPuani] IS NULL AND [KendiPuanTabloId] IS NULL) OR ([KendiTabanPuani] IS NOT NULL AND [KendiTabanPuani] > 0 AND [KendiPuanTabloId] IS NOT NULL)");
            // Gönderilmiş başvuruda genel bilgiler tamdır; GANO ve taban puan, kaynağı yoksa boş kalabilir.
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_Gonderim",
                $"([Durum] = {taslak} AND [GonderilmeZamani] IS NULL) OR ([Durum] <> {taslak} AND [GonderilmeZamani] IS NOT NULL " +
                "AND [GirisTuru] IS NOT NULL AND [OgretimTuru] IS NOT NULL AND [YerlestigiYil] IS NOT NULL AND [PuanSinavi] IS NOT NULL " +
                "AND [StajDurumu] IS NOT NULL AND [OncekiYazOkuluKredi] IS NOT NULL AND [OncekiYazOkuluAkts] IS NOT NULL)");
            t.HasCheckConstraint("CK_YazOkuluBasvurulari_GorusTamamlanma",
                $"([Durum] = {(byte)YazOkuluBasvuruDurumu.GorusTamamlandi} AND [GorusTamamlanmaZamani] IS NOT NULL) OR " +
                $"([Durum] <> {(byte)YazOkuluBasvuruDurumu.GorusTamamlandi} AND [GorusTamamlanmaZamani] IS NULL)");
        });

        builder.Property(b => b.BasvuruNo).IsRequired().HasMaxLength(16).IsUnicode(false);
        builder.HasIndex(b => b.BasvuruNo).IsUnique();
        // Öğrenci başına yaz döneminde bir başvuru (Karar Y-9, geçici).
        builder.HasIndex(b => new { b.OgrenciKullaniciId, b.YazOkuluDonemiId }).IsUnique();

        builder.Property(b => b.Durum).HasConversion<byte>();
        builder.Property(b => b.GirisTuru).HasConversion<byte?>();
        builder.Property(b => b.OgretimTuru).HasConversion<byte?>();
        builder.Property(b => b.PuanSinavi).HasConversion<byte?>();
        builder.Property(b => b.StajDurumu).HasConversion<byte?>();

        builder.Property(b => b.KendiTabanPuani).HasPrecision(OsymTabanPuanCsv.PuanToplamBasamak, OsymTabanPuanCsv.PuanOndalikBasamak);
        builder.Property(b => b.Gano).HasPrecision(5, YazOkuluFormKurallari.GanoOndalikBasamak);
        builder.Property(b => b.GanoKaynagi).HasMaxLength(50);
        builder.Property(b => b.OncekiYazOkuluKredi).HasPrecision(5, 2);
        builder.Property(b => b.OncekiYazOkuluAkts).HasPrecision(5, 2);
        builder.Property(b => b.SuYazOkuluKredi).HasPrecision(5, 2);
        builder.Property(b => b.SuYazOkuluAkts).HasPrecision(5, 2);
        builder.Property(b => b.SonucEpostasiHatasi).HasMaxLength(200);

        builder.Property(b => b.GanoCekilmeZamani).HasColumnType("datetime2");
        builder.Property(b => b.GorusTamamlanmaZamani).HasColumnType("datetime2");
        builder.Property(b => b.SonucEpostasiZamani).HasColumnType("datetime2");
        builder.Property(b => b.OlusturulmaZamani).HasColumnType("datetime2");
        builder.Property(b => b.GuncellenmeZamani).HasColumnType("datetime2");
        builder.Property(b => b.GonderilmeZamani).HasColumnType("datetime2");
        builder.Property(b => b.SurumDamgasi).IsRowVersion();

        // Başvurunun bağlı olduğu kullanıcı, dönem, müfredat ve puan tablosu silinemez.
        builder.HasOne(b => b.Ogrenci).WithMany().HasForeignKey(b => b.OgrenciKullaniciId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Donem).WithMany(d => d.Basvurular).HasForeignKey(b => b.YazOkuluDonemiId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Mufredat).WithMany().HasForeignKey(b => b.MufredatId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OsymTabanPuanTablosu>().WithMany().HasForeignKey(b => b.KendiPuanTabloId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Kullanici>().WithMany().HasForeignKey(b => b.SonIslemYapanKullaniciId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class YazOkuluDersKartiConfiguration : IEntityTypeConfiguration<YazOkuluDersKarti>
{
    public void Configure(EntityTypeBuilder<YazOkuluDersKarti> builder)
    {
        var yok = (byte)TabanPuanKaynagi.Yok;

        builder.ToTable("YazOkuluDersKartlari", t =>
        {
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_Sira", "[Sira] >= 1");
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_DersDurumu", $"[DersDurumu] IN ({EnumDegerleri.Listele<YazOkuluDersDurumu>()})");
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_MevcutNot",
                $"[MevcutNot] IS NULL OR ([MevcutNot] IN ({EnumDegerleri.Listele<HarfNotu>()}) AND [DersDurumu] <> {(byte)YazOkuluDersDurumu.DahaOnceAlinmamis})");
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_Krediler",
                "[DersKredisi] >= 0 AND [DersAktsi] >= 0 AND [YerelKredi] >= 0 AND ([KarsiAkts] IS NULL OR [KarsiAkts] >= 0)");
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_Tarihler", "[YazOkuluBitis] >= [YazOkuluBaslangic]");
            // Elle girilen program tabloya bağlanmaz ve puanı olmaz; listeden seçilen programın satırı bellidir.
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_OgrenciBeyani",
                "([OgrenciBeyani] = 1 AND [OsymProgramPuaniId] IS NULL AND [KarsiTabanPuani] IS NULL) OR " +
                "([OgrenciBeyani] = 0 AND [OsymProgramPuaniId] IS NOT NULL)");
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_KarsiPuan",
                $"([KarsiPuanKaynagi] = {yok} AND [KarsiTabanPuani] IS NULL AND [KarsiPuanKaynakYili] IS NULL) OR " +
                $"([KarsiPuanKaynagi] IN ({(byte)TabanPuanKaynagi.OgrencininYili}, {(byte)TabanPuanKaynagi.EnSonYil}) " +
                "AND [KarsiTabanPuani] IS NOT NULL AND [KarsiTabanPuani] > 0 AND [KarsiPuanKaynakYili] IS NOT NULL)");
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_Gorus",
                "([Gorus] IS NULL AND [GorusGirenKullaniciId] IS NULL AND [GorusZamani] IS NULL) OR " +
                $"([Gorus] IS NOT NULL AND [Gorus] IN ({EnumDegerleri.Listele<YazOkuluGorusu>()}) AND [GorusGirenKullaniciId] IS NOT NULL AND [GorusZamani] IS NOT NULL)");
            t.HasCheckConstraint("CK_YazOkuluDersKartlari_Gerekce",
                $"[Gorus] IS NULL OR [Gorus] <> {(byte)YazOkuluGorusu.UygunDegil} OR ([Gerekce] IS NOT NULL AND LEN([Gerekce]) > 0)");
        });

        builder.Property(k => k.DersKodu).IsRequired().HasMaxLength(16);
        builder.Property(k => k.DersAdi).IsRequired().HasMaxLength(200);
        builder.Property(k => k.KarsiUniversite).IsRequired().HasMaxLength(OsymTabanPuanCsv.AdEnUzun);
        builder.Property(k => k.KarsiProgram).IsRequired().HasMaxLength(OsymTabanPuanCsv.AdEnUzun);
        builder.Property(k => k.KarsiDersKodu).IsRequired().HasMaxLength(YazOkuluFormKurallari.DersKoduEnUzun);
        builder.Property(k => k.KarsiDersAdi).IsRequired().HasMaxLength(YazOkuluFormKurallari.DersAdiEnUzun);
        builder.Property(k => k.TakvimBaglantisi).HasMaxLength(YazOkuluFormKurallari.BaglantiEnUzun);
        builder.Property(k => k.IcerikBaglantisi).HasMaxLength(YazOkuluFormKurallari.BaglantiEnUzun);
        builder.Property(k => k.Gerekce).HasMaxLength(YazOkuluGorusKurallari.GerekceEnUzun);

        builder.Property(k => k.DersKredisi).HasPrecision(5, 2);
        builder.Property(k => k.DersAktsi).HasPrecision(5, 2);
        builder.Property(k => k.YerelKredi).HasPrecision(5, 2);
        builder.Property(k => k.KarsiAkts).HasPrecision(5, 2);
        builder.Property(k => k.KarsiTabanPuani).HasPrecision(OsymTabanPuanCsv.PuanToplamBasamak, OsymTabanPuanCsv.PuanOndalikBasamak);

        builder.Property(k => k.DersDurumu).HasConversion<byte>();
        builder.Property(k => k.MevcutNot).HasConversion<byte?>();
        builder.Property(k => k.KarsiPuanKaynagi).HasConversion<byte>();
        builder.Property(k => k.Gorus).HasConversion<byte?>();
        builder.Property(k => k.GorusZamani).HasColumnType("datetime2");

        // Bir bölüm dersi için bir kart (Karar Y-9, geçici).
        builder.HasIndex(k => new { k.BasvuruId, k.DersId }).IsUnique();
        builder.HasIndex(k => new { k.BasvuruId, k.Sira }).IsUnique();

        // Yalnızca taslak silinir; kartları da silinir.
        builder.HasOne(k => k.Basvuru).WithMany(b => b.Kartlar).HasForeignKey(k => k.BasvuruId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(k => k.Ders).WithMany().HasForeignKey(k => k.DersId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(k => k.DersOgretimDili).WithMany().HasForeignKey(k => k.DersOgretimDiliId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(k => k.KarsiOgretimDili).WithMany().HasForeignKey(k => k.KarsiOgretimDiliId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(k => k.OsymProgramPuani).WithMany().HasForeignKey(k => k.OsymProgramPuaniId).OnDelete(DeleteBehavior.Restrict);
        // SQL Server aynı tabloya iki kademeli silme yolunu kabul etmez; belge silinirken bağlantıyı servis kaldırır.
        builder.HasOne(k => k.IcerikBelge).WithMany().HasForeignKey(k => k.IcerikBelgeId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Kullanici>().WithMany().HasForeignKey(k => k.GorusGirenKullaniciId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class YazOkuluBelgesiConfiguration : IEntityTypeConfiguration<YazOkuluBelgesi>
{
    public void Configure(EntityTypeBuilder<YazOkuluBelgesi> builder)
    {
        builder.ToTable("YazOkuluBelgeleri", t =>
        {
            t.HasCheckConstraint("CK_YazOkuluBelgeleri_Tur", $"[Tur] IN ({(byte)BelgeTuru.Transkript}, {(byte)BelgeTuru.DersIcerigi})");
            t.HasCheckConstraint("CK_YazOkuluBelgeleri_KontrolDurumu", $"[KontrolDurumu] IN ({EnumDegerleri.Listele<BelgeKontrolDurumu>()})");
            t.HasCheckConstraint("CK_YazOkuluBelgeleri_Boyut", "[Boyut] > 0");
            t.HasCheckConstraint("CK_YazOkuluBelgeleri_Sha256", "LEN([Sha256]) = 64");
        });

        builder.Property(b => b.Tur).HasConversion<byte>();
        builder.Property(b => b.KontrolDurumu).HasConversion<byte>();
        builder.Property(b => b.OrijinalAd).IsRequired().HasMaxLength(255);
        builder.Property(b => b.DepoAdi).IsRequired().HasMaxLength(64).IsUnicode(false);
        builder.HasIndex(b => b.DepoAdi).IsUnique();
        builder.Property(b => b.Sha256).IsRequired().HasMaxLength(64).IsFixedLength().IsUnicode(false);
        builder.Property(b => b.KontrolNotu).HasMaxLength(500);
        builder.Property(b => b.YuklenmeZamani).HasColumnType("datetime2");

        builder.HasOne(b => b.Basvuru).WithMany(b => b.Belgeler).HasForeignKey(b => b.BasvuruId).OnDelete(DeleteBehavior.Cascade);
    }
}
