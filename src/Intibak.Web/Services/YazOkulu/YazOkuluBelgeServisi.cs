using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>
/// Yaz okulu başvurusunun belgeleri: transkript ve ders içerikleri. Dosya deposu, tür/boyut/imza doğrulaması ve silme
/// muafiyet belgeleriyle ortaktır. Kayda erişim yetkisi çağıran uç noktada denetlenir.
/// </summary>
public sealed class YazOkuluBelgeServisi(IntibakDbContext db, YazOkuluModulu modul, BelgeServisi belgeler, IBelgeDeposu depo, IDenetimKaydi denetim,
    TimeProvider zaman)
{
    private readonly IntibakDbContext _db = modul.Baglam(db);

    /// <summary>Başvuruya ait belge; başka başvurunun belgesi bu başvuru kimliğiyle bulunamaz.</summary>
    public Task<YazOkuluBelgesi?> GetirAsync(int basvuruId, int belgeId, CancellationToken iptal = default) =>
        _db.YazOkuluBelgeleri.Include(d => d.Basvuru).ThenInclude(b => b.Kartlar).Include(d => d.Basvuru.Donem)
            .SingleOrDefaultAsync(d => d.Id == belgeId && d.BasvuruId == basvuruId, iptal);

    public static string? YuklemeHatasi(YazOkuluBasvuruDurumu durum, BelgeTuru tur, int mevcutSayi) =>
        durum != YazOkuluBasvuruDurumu.Taslak ? "Gönderilmiş başvuruya belge eklenemez."
        : tur is not (BelgeTuru.Transkript or BelgeTuru.DersIcerigi) ? "Belge türünü listeden seçin."
        : mevcutSayi >= BelgeKurallari.EnFazlaBelgeSayisi ? $"Bir başvuruya en fazla {BelgeKurallari.EnFazlaBelgeSayisi} belge yüklenebilir."
        : null;

    /// <summary>Kabul edilmezse nedenini döner. <paramref name="ac"/> her çağrıda dosyanın başından okuyan yeni bir akış vermelidir.</summary>
    public async Task<string?> YukleAsync(YazOkuluBasvurusu b, BelgeTuru tur, string? ad, long boyut, Func<Stream> ac, CancellationToken iptal = default)
    {
        if (b.Durum == YazOkuluBasvuruDurumu.Taslak && YazOkuluFormKurallari.DonemEngeli(b.Donem) is { } kapali) return kapali;
        var sayi = await _db.YazOkuluBelgeleri.CountAsync(d => d.BasvuruId == b.Id, iptal);
        if (YuklemeHatasi(b.Durum, tur, sayi) is { } engel) return engel;

        var (dosya, dosyaHatasi) = await belgeler.DosyayiHazirlaAsync(tur, ad, boyut, ac, iptal,
            await belgeler.AdSoyadAsync(b.OgrenciKullaniciId, iptal));
        if (dosya is null) return dosyaHatasi;
        try
        {
            _db.YazOkuluBelgeleri.Add(new YazOkuluBelgesi
            {
                BasvuruId = b.Id,
                Tur = dosya.Tur,
                OrijinalAd = dosya.OrijinalAd,
                DepoAdi = dosya.DepoAdi,
                Boyut = dosya.Boyut,
                Sha256 = dosya.Sha256,
                YuklenmeZamani = dosya.YuklenmeZamani,
                KontrolDurumu = dosya.KontrolDurumu,
                KontrolNotu = dosya.KontrolNotu,
            });
            BasvuruyuGuncelle(b);
            await _db.SaveChangesAsync(iptal);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            belgeler.DosyalariSil([dosya.DepoAdi]);
            _db.ChangeTracker.Clear();
            return YazOkuluBasvuruServisi.Cakisma;
        }
        catch
        {
            belgeler.DosyalariSil([dosya.DepoAdi]);
            throw;
        }
    }

    /// <summary>Taslaktaki belgeyi siler; belgeyi içerik belgesi olarak gösteren kartlar belgesiz kalır.</summary>
    public async Task<string?> SilAsync(YazOkuluBelgesi belge, CancellationToken iptal = default)
    {
        var b = belge.Basvuru;
        if (b.Durum != YazOkuluBasvuruDurumu.Taslak) return YazOkuluBasvuruServisi.TaslakDegil;
        if (YazOkuluFormKurallari.DonemEngeli(b.Donem) is { } kapali) return kapali;
        foreach (var kart in b.Kartlar.Where(k => k.IcerikBelgeId == belge.Id)) kart.IcerikBelgeId = null;
        _db.YazOkuluBelgeleri.Remove(belge);
        BasvuruyuGuncelle(b);
        try
        {
            await _db.SaveChangesAsync(iptal);
        }
        catch (DbUpdateConcurrencyException)
        {
            _db.ChangeTracker.Clear();
            return YazOkuluBasvuruServisi.Cakisma;
        }
        belgeler.DosyalariSil([belge.DepoAdi]);
        return null;
    }

    /// <summary>Dosya diskte yoksa null. İndirme işlem kaydına yazılamazsa dosya verilmez.</summary>
    public async Task<Stream?> IndirmekIcinAcAsync(YazOkuluBelgesi belge, DenetimAktoru aktor)
    {
        Stream akis;
        try { akis = depo.Ac(belge.DepoAdi); }
        catch (Exception hata) when (hata is FileNotFoundException or DirectoryNotFoundException) { return null; }
        try
        {
            await denetim.YazAsync(IslemTuru.BelgeIndirildi, aktor,
                new { modul = "YazOkulu", yazOkuluBelgeId = belge.Id, yazOkuluBasvuruId = belge.BasvuruId, belge.Tur });
            return akis;
        }
        catch
        {
            await akis.DisposeAsync();
            throw;
        }
    }

    // Başvuru satırı da güncellenir: gönderimle aynı anda gelen belge işlemi rowversion çakışmasıyla reddedilir.
    private void BasvuruyuGuncelle(YazOkuluBasvurusu b)
    {
        b.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        _db.Entry(b).Property(x => x.GuncellenmeZamani).IsModified = true;
    }
}
