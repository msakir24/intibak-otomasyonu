using System.Security.Cryptography;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.MufredatAktarimi;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.YazOkulu;

public static class SqlHatasi
{
    /// <summary>SQL Server 2601 / 2627: benzersiz indeks veya anahtar ihlali.</summary>
    public static bool BenzersizlikMi(DbUpdateException hata) => hata.InnerException is SqlException { Number: 2601 or 2627 };

    /// <summary>
    /// SQL Server 1205: işlem deadlock kurbanı seçilip geri alındı. EF bunu <see cref="InvalidOperationException"/> veya
    /// <see cref="DbUpdateException"/> içine sarabildiği için istisna zincirinin tamamına bakılır.
    /// </summary>
    public static bool KilitlenmeMi(Exception hata)
    {
        for (var h = hata; h is not null; h = h.InnerException)
            if (h is SqlException { Number: 1205 }) return true;
        return false;
    }
}

public sealed record OsymTabloOzeti(int Id, short Yil, OsymSinavi Sinav, string DosyaAdi, DateTime YuklenmeZamani, string Yukleyen,
    int ProgramSayisi, bool Etkin);

/// <summary>Öğrencinin seçebileceği karşı program.</summary>
public sealed record OsymProgramSecenegi(int Id, short Yil, string ProgramKodu, string UniversiteAdi, string? BirimAdi, string ProgramAdi,
    OsymOgretimTuru OgretimTuru, OsymBursDurumu? BursDurumu);

/// <param name="Bildirimler">Hatalar ve uyarılar; hata varsa hiçbir şey kaydedilmemiştir.</param>
public sealed record OsymYuklemeSonucu(int? TabloId, int ProgramSayisi, IReadOnlyList<AktarimBildirimi> Bildirimler)
{
    public bool Basarili => TabloId is not null;
}

/// <summary>
/// ÖSYM taban puan tablolarının yüklenmesi ve puan seçimi için okunması (Yönerge Md. 26). Yükleme yetkisi (Komisyon
/// politikası) çağıran uç noktada denetlenir.
/// </summary>
public sealed class OsymTabanPuanServisi(IntibakDbContext db, YazOkuluModulu modul, YazOkuluKuralAyarlari ayar, IDenetimKaydi denetim, TimeProvider zaman)
{
    public const long EnBuyukBoyut = 20L * 1024 * 1024;
    public const int AramaEnFazla = 50;
    public const int AramaEnKisa = 3;

    private readonly IntibakDbContext _db = modul.Baglam(db);

    public Task<List<OsymTabloOzeti>> ListeleAsync(CancellationToken iptal = default) => ListeSorgusu(_db).ToListAsync(iptal);

    public static IQueryable<OsymTabloOzeti> ListeSorgusu(IntibakDbContext db) =>
        from t in db.OsymTabanPuanTablolari.AsNoTracking()
        join k in db.Users on t.YukleyenKullaniciId equals k.Id
        orderby t.Yil descending, t.Sinav, t.YuklenmeZamani descending
        select new OsymTabloOzeti(t.Id, t.Yil, t.Sinav, t.DosyaAdi, t.YuklenmeZamani, k.AdSoyad, t.ProgramSayisi, t.Etkin);

    /// <summary>
    /// Yılın tablosunu yükler. Aynı yıl ve sınavın önceki tablosu silinmez, etkinliği kalkar; gönderilmiş başvurulardaki
    /// puanlar değişmez (Karar Y-3, geçici). Tek hata varsa hiçbir şey yazılmaz.
    /// </summary>
    public async Task<OsymYuklemeSonucu> YukleAsync(short yil, OsymSinavi sinav, string? dosyaAdi, byte[] icerik, DenetimAktoru aktor,
        CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(aktor.Id);
        if (YuklemeHatasi(yil, sinav, dosyaAdi, icerik.LongLength, zaman.GetLocalNow().Year) is { } hata)
            return new OsymYuklemeSonucu(null, 0, [new AktarimBildirimi(BildirimDuzeyi.Hata, "Dosya", null, null, hata)]);

        var (programlar, bildirimler) = OsymTabanPuanCsv.Oku(icerik);
        if (bildirimler.HataVarMi) return new OsymYuklemeSonucu(null, 0, bildirimler.Tumu);

        var tablo = new OsymTabanPuanTablosu
        {
            Yil = yil,
            Sinav = sinav,
            DosyaAdi = BelgeKurallari.GuvenliAd(dosyaAdi!),
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(icerik)),
            YuklenmeZamani = zaman.GetUtcNow().UtcDateTime,
            YukleyenKullaniciId = aktor.Id,
            ProgramSayisi = programlar.Count,
            Etkin = true,
            Programlar = programlar.ToList(),
        };

        await using var islem = await _db.Database.BeginTransactionAsync(iptal);
        try
        {
            // Filtreli benzersiz indeks yüzünden önce eski tablonun etkinliği kaldırılır.
            var degistirilen = await _db.OsymTabanPuanTablolari.Where(t => t.Yil == yil && t.Sinav == sinav && t.Etkin)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Etkin, false), iptal);
            _db.OsymTabanPuanTablolari.Add(tablo);
            await denetim.YazAsync(IslemTuru.OsymTablosuYuklendi, aktor,
                new { yil, sinav = sinav.ToString(), tablo.DosyaAdi, tablo.Sha256, tablo.ProgramSayisi, oncekiDegistirildi = degistirilen > 0 });
            await islem.CommitAsync(iptal);
        }
        catch (DbUpdateException e) when (SqlHatasi.BenzersizlikMi(e))
        {
            _db.ChangeTracker.Clear();
            return new OsymYuklemeSonucu(null, 0,
                [new AktarimBildirimi(BildirimDuzeyi.Hata, "Dosya", null, null, "Aynı yılın tablosu bu sırada başka bir kullanıcı tarafından yüklendi.")]);
        }
        return new OsymYuklemeSonucu(tablo.Id, tablo.ProgramSayisi, bildirimler.Tumu);
    }

    public static string? YuklemeHatasi(short yil, OsymSinavi sinav, string? dosyaAdi, long boyut, int buYil)
    {
        if (!OgrenciProfiliKurallari.GirisYiliGecerliMi(yil, buYil)) return "Tablonun yılı geçerli değil.";
        if (!Enum.IsDefined(sinav)) return "Sınavı seçin (YKS veya DGS).";
        if (string.IsNullOrWhiteSpace(dosyaAdi) || !Path.GetExtension(BelgeKurallari.GuvenliAd(dosyaAdi)).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return "Yalnızca CSV dosyası yüklenebilir.";
        if (boyut == 0) return "Dosya boş.";
        return boyut > EnBuyukBoyut ? "Dosya en fazla 20 MB olabilir." : null;
    }

    /// <summary>
    /// Karşı program arama. Öğrencinin yılının tablosu ve yüklü en son yılın tablosu taranır; aynı kod ikisinde de varsa
    /// öğrencinin yılındaki satır verilir. Yılın tablosu yüklü değilse sonuç yalnızca en son yıldandır.
    /// </summary>
    public async Task<IReadOnlyList<OsymProgramSecenegi>> ProgramAraAsync(short? yil, OsymSinavi sinav, string? arama, CancellationToken iptal = default)
    {
        var kelimeler = (arama ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (kelimeler.Sum(k => k.Length) < AramaEnKisa) return [];

        var enSonYil = await _db.OsymTabanPuanTablolari.Where(t => t.Sinav == sinav && t.Etkin).MaxAsync(t => (short?)t.Yil, iptal);
        if (enSonYil is null) return [];

        var satirlar = await AramaSorgusu(_db, sinav, [yil ?? enSonYil.Value, enSonYil.Value], kelimeler).Take(AramaEnFazla * 2).ToListAsync(iptal);
        return satirlar.OrderBy(s => s.Yil != yil).DistinctBy(s => s.ProgramKodu, TurkceKarsilastirma.Karsilastirici)
            .OrderBy(s => s.UniversiteAdi, TurkceKarsilastirma.Karsilastirici).ThenBy(s => s.ProgramAdi, TurkceKarsilastirma.Karsilastirici)
            .Take(AramaEnFazla).ToList();
    }

    public static IQueryable<OsymProgramSecenegi> AramaSorgusu(IntibakDbContext db, OsymSinavi sinav, short[] yillar, IEnumerable<string> kelimeler)
    {
        var sorgu = db.OsymProgramPuanlari.AsNoTracking().Where(p => p.Tablo.Etkin && p.Tablo.Sinav == sinav && yillar.Contains(p.Tablo.Yil));
        foreach (var kelime in kelimeler)
        {
            sorgu = sorgu.Where(p => p.UniversiteAdi.Contains(kelime) || p.ProgramAdi.Contains(kelime) || p.ProgramKodu == kelime);
        }
        return sorgu.OrderBy(p => p.UniversiteAdi).ThenBy(p => p.ProgramAdi).ThenBy(p => p.ProgramKodu)
            .Select(p => new OsymProgramSecenegi(p.Id, p.Tablo.Yil, p.ProgramKodu, p.UniversiteAdi, p.BirimAdi, p.ProgramAdi, p.OgretimTuru, p.BursDurumu));
    }

    /// <summary>Öğrencinin kendi programının taban puanı; yılın tablosu veya bölümün program kodu yoksa boş.</summary>
    public async Task<SecilenPuan> KendiPuanAsync(short yil, OsymSinavi sinav, CancellationToken iptal = default)
    {
        if (modul.BolumProgramKodu(sinav) is not { } kod) return SecilenPuan.Yok;
        var satirlar = await AdaySorgusu(_db, sinav, kod, null, null).ToListAsync(iptal);
        return TabanPuanSecimi.KendiPuan(yil, kod, satirlar, ayar);
    }

    public async Task<SecilenPuan> KarsiPuanAsync(short yil, OsymSinavi sinav, OsymProgramPuani secilen, CancellationToken iptal = default)
    {
        var yukluYillar = await _db.OsymTabanPuanTablolari.Where(t => t.Sinav == sinav && t.Etkin).Select(t => t.Yil).ToListAsync(iptal);
        var satirlar = await AdaySorgusu(_db, sinav, secilen.ProgramKodu, secilen.UniversiteAdi, secilen.ProgramAdi).ToListAsync(iptal);
        var secilenSatir = new OsymSatiri(secilen.TabloId, 0, secilen.ProgramKodu, secilen.UniversiteAdi, secilen.BirimAdi, secilen.ProgramAdi,
            secilen.UniversiteTuru, secilen.PuanTuru, secilen.OgretimTuru, secilen.BursDurumu, secilen.EnKucukPuan);
        return TabanPuanSecimi.KarsiPuan(yil, secilenSatir, yukluYillar, satirlar, ayar);
    }

    /// <summary>
    /// Etkin tablolarda, verilen koddaki satırlar ve onların aynı üniversite + programdaki karşılıkları (burssuz veya
    /// normal öğretim satırını bulmak için). Ad verilmezse karşılıklar koda göre bulunur.
    /// </summary>
    public static IQueryable<OsymSatiri> AdaySorgusu(IntibakDbContext db, OsymSinavi sinav, string kod, string? universite, string? program)
    {
        var etkin = db.OsymProgramPuanlari.AsNoTracking().Where(p => p.Tablo.Etkin && p.Tablo.Sinav == sinav);
        return etkin
            .Where(p => p.ProgramKodu == kod || (p.UniversiteAdi == universite && p.ProgramAdi == program)
                        || etkin.Any(x => x.ProgramKodu == kod && x.TabloId == p.TabloId && x.UniversiteAdi == p.UniversiteAdi && x.ProgramAdi == p.ProgramAdi))
            .Select(p => new OsymSatiri(p.TabloId, p.Tablo.Yil, p.ProgramKodu, p.UniversiteAdi, p.BirimAdi, p.ProgramAdi, p.UniversiteTuru,
                p.PuanTuru, p.OgretimTuru, p.BursDurumu, p.EnKucukPuan));
    }
}
