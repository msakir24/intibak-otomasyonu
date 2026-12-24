using System.Data;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.YazOkulu;

public sealed record YazOkuluListeSatiri(int Id, string BasvuruNo, string OgrenciNo, string AdSoyad, YazOkuluBasvuruDurumu Durum,
    DateTime? GonderilmeZamani, int DersSayisi, int GorusSayisi, DateTime? SonucEpostasiZamani, string? SonucEpostasiHatasi);

/// <summary>
/// Komisyonun ders bazında görüşleri (Yönerge Md. 19). Başvuru kilitlenmez; son kaydeden sürüm damgasıyla denetlenir. Yetki
/// (Komisyon politikası) çağıran uç noktada denetlenir. Kurallar <see cref="YazOkuluGorusKurallari"/> içindedir.
/// </summary>
public sealed class YazOkuluGorusServisi(IntibakDbContext db, YazOkuluModulu modul, YazOkuluKuralAyarlari ayar, IDenetimKaydi denetim, TimeProvider zaman)
{
    private readonly IntibakDbContext _db = modul.Baglam(db);

    /// <summary>Dönemin gönderilmiş başvuruları, gönderim sırasıyla.</summary>
    public Task<List<YazOkuluListeSatiri>> ListeleAsync(int donemId, CancellationToken iptal = default) =>
        ListeSorgusu(_db, donemId).ToListAsync(iptal);

    public static IQueryable<YazOkuluListeSatiri> ListeSorgusu(IntibakDbContext db, int donemId) =>
        db.YazOkuluBasvurulari.AsNoTracking()
            .Where(b => b.YazOkuluDonemiId == donemId && b.Durum != YazOkuluBasvuruDurumu.Taslak)
            .OrderBy(b => b.GonderilmeZamani).ThenBy(b => b.Id)
            .Select(b => new YazOkuluListeSatiri(b.Id, b.BasvuruNo, b.Ogrenci.UserName!, b.Ogrenci.AdSoyad, b.Durum, b.GonderilmeZamani,
                b.Kartlar.Count, b.Kartlar.Count(k => k.Gorus != null), b.SonucEpostasiZamani, b.SonucEpostasiHatasi));

    /// <summary>Yalnızca gönderilmiş başvuru; taslak personele görünmez.</summary>
    public Task<YazOkuluBasvurusu?> GetirAsync(int id, CancellationToken iptal = default) =>
        YazOkuluBasvuruServisi.AyrintiSorgusu(_db).SingleOrDefaultAsync(b => b.Id == id && b.Durum != YazOkuluBasvuruDurumu.Taslak, iptal);

    /// <summary>Ara kayıt: verilen kartların görüşlerini yazar. Görüşsüz kart kabul edilir; tek hata varsa hiçbiri yazılmaz.</summary>
    public Task<KomisyonIslemSonucu> GorusKaydetAsync(int id, byte[] beklenenSurum, DenetimAktoru aktor, IReadOnlyList<KartGorusu> gorusler,
        CancellationToken iptal = default) =>
        CalistirAsync(id, beklenenSurum, aktor, IslemTuru.YazOkuluGorusuGirildi, (b, simdi) =>
        {
            var (hatalar, degisenler) = YazOkuluGorusKurallari.Uygula(b, gorusler, aktor.Id!, simdi, ayar);
            return (hatalar, degisenler.Count == 0 ? null : new
            {
                yazOkuluBasvuruId = b.Id,
                b.BasvuruNo,
                kartlar = b.Kartlar.Where(k => degisenler.Contains(k.Id)).Select(k => new { k.Id, k.DersKodu, k.Gorus, k.Gerekce }).ToList(),
            });
        }, iptal);

    public Task<KomisyonIslemSonucu> TamamlaAsync(int id, byte[] beklenenSurum, DenetimAktoru aktor, CancellationToken iptal = default) =>
        CalistirAsync(id, beklenenSurum, aktor, IslemTuru.YazOkuluGorusuTamamlandi, (b, simdi) =>
        {
            var engeller = YazOkuluGorusKurallari.TamamlamaEngelleri(b);
            if (engeller.Count > 0) return (engeller, null);
            b.Durum = YazOkuluBasvuruDurumu.GorusTamamlandi;
            b.GorusTamamlanmaZamani = simdi;
            return ([], new { yazOkuluBasvuruId = b.Id, b.BasvuruNo });
        }, iptal);

    public Task<KomisyonIslemSonucu> YenidenAcAsync(int id, byte[] beklenenSurum, DenetimAktoru aktor, CancellationToken iptal = default) =>
        CalistirAsync(id, beklenenSurum, aktor, IslemTuru.YazOkuluGorusuYenidenAcildi, (b, _) =>
        {
            if (YazOkuluGorusKurallari.YenidenAcmaEngeli(b) is { } engel) return ([engel], null);
            b.Durum = YazOkuluBasvuruDurumu.Gonderildi;
            b.GorusTamamlanmaZamani = null;
            return ([], new { yazOkuluBasvuruId = b.Id, b.BasvuruNo });
        }, iptal);

    // Serializable: aynı anda yapılan sonuç yayını ile görüş değişikliği birbirini görmeden tamamlanamaz.
    private async Task<KomisyonIslemSonucu> CalistirAsync(int id, byte[] beklenenSurum, DenetimAktoru aktor, IslemTuru tur,
        Func<YazOkuluBasvurusu, DateTime, (IReadOnlyList<string> Hatalar, object? Ayrinti)> uygula, CancellationToken iptal)
    {
        ArgumentException.ThrowIfNullOrEmpty(aktor.Id);
        _db.ChangeTracker.Clear();
        try
        {
            await using var islem = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, iptal);
            if (await GetirAsync(id, iptal) is not { } b) return Hata([YazOkuluGorusKurallari.Bulunamadi]);
            if (!b.SurumDamgasi.AsSpan().SequenceEqual(beklenenSurum)) return Hata([YazOkuluGorusKurallari.Cakisma]);

            var simdi = zaman.GetUtcNow().UtcDateTime;
            var (hatalar, ayrinti) = uygula(b, simdi);
            if (hatalar.Count > 0) return Hata(hatalar);
            if (ayrinti is null) return new KomisyonIslemSonucu([], b.SurumDamgasi); // değişiklik yok

            b.SonIslemYapanKullaniciId = aktor.Id;
            b.GuncellenmeZamani = simdi;
            _db.Entry(b).Property(x => x.GuncellenmeZamani).IsModified = true;
            await denetim.YazAsync(tur, aktor, ayrinti);
            await islem.CommitAsync(iptal);
            return new KomisyonIslemSonucu([], b.SurumDamgasi);
        }
        catch (Exception hata) when (hata is DbUpdateConcurrencyException || SqlHatasi.KilitlenmeMi(hata))
        {
            return Hata([YazOkuluGorusKurallari.Cakisma]);
        }

        KomisyonIslemSonucu Hata(IReadOnlyList<string> iletiler)
        {
            _db.ChangeTracker.Clear();
            return new KomisyonIslemSonucu(iletiler, null);
        }
    }
}
