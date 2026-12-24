using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.YazOkulu;

/// <param name="Durum">Boşsa o yıl için "Belirtilmedi".</param>
public sealed record DersYazDurumuSatiri(int DersId, string Kod, string Ad, byte? Yariyil, YazOkuluDurumu? Durum);

/// <summary>
/// Bölüm derslerinin yıl bazında yaz okulunda açılma durumu (Yönerge Md. 6, 18). Müfredat yeniden içe aktarılmadan
/// güncellenir. Yetki (Komisyon politikası) çağıran uç noktada denetlenir.
/// </summary>
public sealed class DersYazOkuluDurumuServisi(IntibakDbContext db, YazOkuluModulu modul, IDenetimKaydi denetim, TimeProvider zaman)
{
    private readonly IntibakDbContext _db = modul.Baglam(db);

    public Task<List<DersYazDurumuSatiri>> ListeleAsync(int mufredatId, short yil, CancellationToken iptal = default) =>
        ListeSorgusu(_db, mufredatId, yil).ToListAsync(iptal);

    public static IQueryable<DersYazDurumuSatiri> ListeSorgusu(IntibakDbContext db, int mufredatId, short yil) =>
        db.Dersler.AsNoTracking().Where(d => d.MufredatId == mufredatId).OrderBy(d => d.Yariyil == null).ThenBy(d => d.Yariyil).ThenBy(d => d.Kod)
            .Select(d => new DersYazDurumuSatiri(d.Id, d.Kod, d.Ad, d.Yariyil,
                db.DersYazOkuluDurumlari.Where(y => y.DersId == d.Id && y.Yil == yil).Select(y => (YazOkuluDurumu?)y.Durum).SingleOrDefault()));

    public static string? DegisiklikEngeli(short yil, int buYil, bool sonucYayinlandi) =>
        yil < buYil || yil > buYil + 1 ? $"Yaz okulu yılı {buYil} veya {buYil + 1} olabilir."
        : sonucYayinlandi ? "Sonuçları yayınlanmış yaz döneminin ders durumları değiştirilemez."
        : null;

    /// <summary>Verilen derslerin durumunu yazar; boş durum kaydı kaldırır. Hata yoksa null; yalnızca gerçek değişiklikler kaydedilir.</summary>
    public async Task<string?> KaydetAsync(int mufredatId, short yil, IReadOnlyDictionary<int, YazOkuluDurumu?> durumlar, DenetimAktoru aktor,
        CancellationToken iptal = default)
    {
        var yayinlandi = await _db.YazOkuluDonemleri.AnyAsync(d => d.Yil == yil && d.SonucYayinlanmaZamani != null, iptal);
        if (DegisiklikEngeli(yil, zaman.GetLocalNow().Year, yayinlandi) is { } engel) return engel;
        if (durumlar.Values.Any(d => d is { } deger && !Enum.IsDefined(deger))) return "Durumu listeden seçin.";

        var kimlikler = durumlar.Keys.ToList();
        var dersler = await _db.Dersler.AsNoTracking().Where(d => d.MufredatId == mufredatId && kimlikler.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.Kod, iptal);
        if (dersler.Count != kimlikler.Count) return "Ders bu müfredatta bulunamadı.";
        var mevcut = await _db.DersYazOkuluDurumlari.Where(y => y.Yil == yil && kimlikler.Contains(y.DersId)).ToDictionaryAsync(y => y.DersId, iptal);

        var degisenler = new List<object>();
        foreach (var (dersId, yeni) in durumlar)
        {
            var kayit = mevcut.GetValueOrDefault(dersId);
            if (kayit?.Durum == yeni) continue;
            degisenler.Add(new { dersId, kod = dersler[dersId], eski = kayit?.Durum, yeni });
            if (yeni is null) _db.DersYazOkuluDurumlari.Remove(kayit!);
            else if (kayit is null) _db.DersYazOkuluDurumlari.Add(new DersYazOkuluDurumu { DersId = dersId, Yil = yil, Durum = yeni.Value });
            else kayit.Durum = yeni.Value;
        }
        if (degisenler.Count == 0) return null;
        try
        {
            await denetim.YazAsync(IslemTuru.DersYazOkuluDurumuDegistirildi, aktor, new { mufredatId, yil, degisenler });
            return null;
        }
        catch (DbUpdateException hata) when (hata is DbUpdateConcurrencyException || SqlHatasi.BenzersizlikMi(hata))
        {
            _db.ChangeTracker.Clear();
            return "Ders durumları bu sırada başka bir kullanıcı tarafından değiştirildi. Sayfayı yenileyip yeniden deneyin.";
        }
    }
}
