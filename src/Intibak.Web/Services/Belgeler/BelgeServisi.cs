using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.Belgeler;

/// <summary>
/// Başvuru belgelerinin yüklenmesi, listelenmesi ve silinmesi. Kayda erişim yetkisi controller'da denetlenir; burada
/// yalnızca durum ve dosya kuralları uygulanır. Belge yalnızca taslak başvuruya eklenir ve taslaktan silinir.
/// </summary>
public class BelgeServisi(
    IntibakDbContext db,
    IBelgeDeposu depo,
    IBelgeKontrolu kontrol,
    TimeProvider zaman,
    ILogger<BelgeServisi> gunluk,
    IDenetimKaydi denetim,
    IConfiguration? yapilandirma = null)
{
    public Task<List<Belge>> ListeleAsync(int basvuruId) =>
        db.Belgeler.AsNoTracking()
            .Where(b => b.BasvuruId == basvuruId)
            .OrderBy(b => b.Tur).ThenBy(b => b.YuklenmeZamani)
            .ToListAsync();

    /// <summary>Başvuruya ait belge; başka başvurunun belgesi bu başvuru kimliğiyle bulunamaz.</summary>
    public Task<Belge?> GetirAsync(int basvuruId, int belgeId) =>
        db.Belgeler.Include(b => b.Basvuru).SingleOrDefaultAsync(b => b.Id == belgeId && b.BasvuruId == basvuruId);

    public Stream Ac(Belge belge) => depo.Ac(belge.DepoAdi);

    /// <summary>Belge kontrolünde ad eşleştirmesi için başvuranın adı.</summary>
    internal Task<string?> AdSoyadAsync(string kullaniciId, CancellationToken iptal) =>
        db.Users.Where(k => k.Id == kullaniciId).Select(k => (string?)k.AdSoyad).SingleOrDefaultAsync(iptal);

    // Taslakların silinebilmesi için indirme kaydı taslağa yabancı anahtarla bağlanmaz.
    public async Task<Stream?> IndirmekIcinAcAsync(Belge belge, DenetimAktoru aktor)
    {
        Stream akis;
        try { akis = Ac(belge); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }

        try
        {
            await denetim.YazAsync(IslemTuru.BelgeIndirildi, aktor,
                new { belgeId = belge.Id, basvuruId = belge.BasvuruId, belge.Tur },
                belge.Basvuru.Durum != BasvuruDurumu.Taslak ? belge.BasvuruId : null);
            return akis;
        }
        catch
        {
            await akis.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Dosyayı doğrular ve kaydeder. Kabul edilmezse kullanıcıya gösterilecek nedeni döner; dosya o durumda diske yazılmaz.
    /// <paramref name="ac"/> her çağrıda dosyanın başından okuyan yeni bir akış vermelidir.
    /// </summary>
    public async Task<string?> YukleAsync(MuafiyetBasvurusu basvuru, BelgeTuru tur, string? ad, long boyut, Func<Stream> ac,
        CancellationToken iptal = default)
    {
        if (!BasvuruKurallari.DegistirilebilirMi(basvuru.Durum)) return "Gönderilmiş başvuruya belge eklenemez.";
        if (!BelgeKurallari.OgrenciTurleri.Any(t => t.Deger == tur)) return "Belge türünü listeden seçin.";
        if (await db.Belgeler.CountAsync(b => b.BasvuruId == basvuru.Id, iptal) >= BelgeKurallari.EnFazlaBelgeSayisi)
        {
            return $"Bir başvuruya en fazla {BelgeKurallari.EnFazlaBelgeSayisi} belge yüklenebilir.";
        }

        var (belge, belgeHatasi) = await DosyayiHazirlaAsync(tur, ad, boyut, ac, iptal,
            await AdSoyadAsync(basvuru.OgrenciKullaniciId, iptal));
        if (belge is null) return belgeHatasi;

        try
        {
            belge.BasvuruId = basvuru.Id;
            db.Belgeler.Add(belge);
            basvuru.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(iptal);
            return null;
        }
        catch
        {
            DosyalariSil([belge.DepoAdi]);
            throw;
        }
    }

    /// <summary>Doğrulanmış dosyayı depoya yazar. Dönen belgenin veritabanı kaydı ve başarısızlık temizliği çağırana aittir.</summary>
    internal async Task<(Belge? Belge, string? Hata)> DosyayiHazirlaAsync(BelgeTuru tur, string? ad, long boyut,
        Func<Stream> ac, CancellationToken iptal, string? sahibi = null)
    {
        var imza = new byte[BelgeKurallari.ImzaUzunlugu];
        int okunan;
        await using (var akis = ac())
        {
            okunan = await akis.ReadAtLeastAsync(imza, imza.Length, throwOnEndOfStream: false, iptal);
        }
        if (BelgeKurallari.DosyaHatasi(ad, boyut, imza.AsSpan(0, okunan)) is { } hata) return (null, hata);

        (string DepoAdi, long Boyut, string Sha256) kayit;
        await using (var akis = ac())
        {
            kayit = await depo.KaydetAsync(akis, iptal);
        }
        // Bildirilen boyut istemciden gelir; asıl sınır yazılan bayt sayısına göre de denetlenir.
        if (kayit.Boyut > BelgeKurallari.EnBuyukBoyut || kayit.Boyut <= 0)
        {
            DosyalariSil([kayit.DepoAdi]);
            return (null, "Dosya en fazla 10 MB olabilir.");
        }

        try
        {
            (BelgeKontrolDurumu Durum, string? Not) sonuc;
            if (yapilandirma is not null && BelgeKontrolAyarlari.EtkinMi(yapilandirma, kontrol))
            {
                await using var akis = depo.Ac(kayit.DepoAdi);
                sonuc = await kontrol.KontrolEtAsync(tur, akis, iptal, sahibi);
            }
            else
            {
                sonuc = await new KapaliBelgeKontrolu().KontrolEtAsync(tur, Stream.Null, iptal);
            }

            return (new Belge
            {
                Tur = tur,
                OrijinalAd = BelgeKurallari.GuvenliAd(ad!),
                DepoAdi = kayit.DepoAdi,
                Boyut = kayit.Boyut,
                Sha256 = kayit.Sha256,
                YuklenmeZamani = zaman.GetUtcNow().UtcDateTime,
                KontrolDurumu = sonuc.Durum,
                KontrolNotu = sonuc.Not,
            }, null);
        }
        catch
        {
            // Kayıt oluşmadıysa diskte sahipsiz dosya bırakılmaz.
            DosyalariSil([kayit.DepoAdi]);
            throw;
        }
    }

    public async Task SilAsync(Belge belge)
    {
        if (!BasvuruKurallari.DegistirilebilirMi(belge.Basvuru.Durum))
        {
            throw new InvalidOperationException("Gönderilmiş başvurunun belgesi silinemez.");
        }
        // Bu belgeyi içerik belgesi olarak gösteren dersler belgesiz kalır; bağlantı ve silme tek transaction'dadır.
        await using var islem = await db.Database.BeginTransactionAsync();
        await db.TranskriptDersleri.Where(d => d.IcerikBelgeId == belge.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.IcerikBelgeId, (int?)null));
        db.Belgeler.Remove(belge);
        belge.Basvuru.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
        await islem.CommitAsync();
        DosyalariSil([belge.DepoAdi]);
    }

    /// <summary>Kayıtları silinmiş belgelerin dosyalarını siler. Silinemeyen dosya günlüğe yazılır; işlem durmaz.</summary>
    public void DosyalariSil(IEnumerable<string> depoAdlari)
    {
        foreach (var depoAdi in depoAdlari)
        {
            try
            {
                depo.Sil(depoAdi);
            }
            catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
            {
                gunluk.LogWarning(hata, "Belge dosyası silinemedi: {DepoAdi}", depoAdi);
            }
        }
    }
}
