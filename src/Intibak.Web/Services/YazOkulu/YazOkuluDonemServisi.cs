using System.Collections.Concurrent;
using System.Data;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.YazOkulu;

public sealed record YazOkuluDonemOzeti(int Id, short Yil, bool Acik, DateTime AcilmaZamani, DateTime? KapanmaZamani, DateTime? SonucYayinlanmaZamani,
    int TaslakSayisi, int BekleyenSayisi, int TamamlananSayisi, int EpostasiGitmeyenSayisi);

/// <param name="Gonderilen">Bu çağrıda gönderilenler.</param>
/// <param name="Kalan">Gönderilemeyen veya denenmeyenler; yeniden denenebilir.</param>
/// <param name="Suruyor">Aynı dönemin gönderimi başka bir istekte sürüyordu; bu çağrı hiçbir şey yapmadı.</param>
public sealed record EpostaGonderimSonucu(int Gonderilen, int Kalan, bool Suruyor = false);

/// <param name="Eposta">Yayın başarılıysa e-posta gönderiminin sonucu; e-posta hatası yayını geri almaz.</param>
public sealed record YayinSonucu(IReadOnlyList<string> Hatalar, EpostaGonderimSonucu? Eposta)
{
    public bool Basarili => Hatalar.Count == 0;
}

/// <summary>
/// Yaz okulu döneminin açılması, kapatılması ve sonuçların yayınlanması (Yönerge Md. 6, 20). Yetki (Komisyon başkanı;
/// Karar Y-8, geçici) çağıran uç noktada denetlenir.
/// </summary>
public sealed class YazOkuluDonemServisi(IntibakDbContext db, YazOkuluModulu modul, IDenetimKaydi denetim, ISonucPostasi posta, TimeProvider zaman,
    ILogger<YazOkuluDonemServisi> gunluk)
{
    public const string Cakisma = "Dönem bu sırada başka bir kullanıcı tarafından değiştirildi. Sayfayı yenileyip yeniden deneyin.";

    // Sunucuya ulaşılamıyorsa kalan bütün alıcılar için zaman aşımı beklenmez.
    private const int ArtArdaHataSiniri = 3;

    // Sonuç e-postası gönderimi süren dönemler. Uygulama içi kilittir: tek uygulama örneği varsayılır.
    private static readonly ConcurrentDictionary<int, byte> GonderimiSurenler = new();

    private readonly IntibakDbContext _db = modul.Baglam(db);

    /// <summary>Dönemin gönderim kilidi; başka bir istek tutuyorsa beklemeden null döner. Bırakmak için Dispose edilir.</summary>
    public static IDisposable? GonderimKilidiAl(int donemId) => GonderimiSurenler.TryAdd(donemId, 0) ? new GonderimKilidi(donemId) : null;

    private sealed class GonderimKilidi(int donemId) : IDisposable
    {
        private int _birakildi;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _birakildi, 1) == 0) GonderimiSurenler.TryRemove(donemId, out _);
        }
    }

    public Task<List<YazOkuluDonemOzeti>> ListeleAsync(CancellationToken iptal = default) => ListeSorgusu(_db).ToListAsync(iptal);

    public static IQueryable<YazOkuluDonemOzeti> ListeSorgusu(IntibakDbContext db) =>
        db.YazOkuluDonemleri.AsNoTracking().OrderByDescending(d => d.Yil)
            .Select(d => new YazOkuluDonemOzeti(d.Id, d.Yil, d.Acik, d.AcilmaZamani, d.KapanmaZamani, d.SonucYayinlanmaZamani,
                d.Basvurular.Count(b => b.Durum == YazOkuluBasvuruDurumu.Taslak),
                d.Basvurular.Count(b => b.Durum == YazOkuluBasvuruDurumu.Gonderildi),
                d.Basvurular.Count(b => b.Durum == YazOkuluBasvuruDurumu.GorusTamamlandi),
                d.SonucYayinlanmaZamani == null ? 0
                    : d.Basvurular.Count(b => b.Durum == YazOkuluBasvuruDurumu.GorusTamamlandi && b.SonucEpostasiZamani == null)));

    /// <summary>Dönem yalnızca içinde bulunulan veya sonraki takvim yılının yazı için açılır.</summary>
    public static string? AcmaEngeli(short yil, int buYil, YazOkuluDonemi? ayniYil, YazOkuluDonemi? acik) =>
        yil < buYil || yil > buYil + 1 ? $"Dönem yılı {buYil} veya {buYil + 1} olabilir."
        : ayniYil?.SonucYayinlanmaZamani is not null ? "Sonuçları yayınlanmış dönem yeniden açılamaz."
        : acik is not null ? acik.Yil == yil ? "Bu dönem zaten açık." : $"Önce {acik.Yil} dönemini kapatın; aynı anda yalnızca bir dönem açık olabilir."
        : null;

    /// <summary>Yılın dönemini oluşturup açar; daha önce kapatılmış ve sonucu yayınlanmamışsa yeniden açar. Hata yoksa null.</summary>
    public async Task<string?> AcAsync(short yil, DenetimAktoru aktor, CancellationToken iptal = default)
    {
        var donemler = await _db.YazOkuluDonemleri.Where(d => d.Yil == yil || d.Acik).ToListAsync(iptal);
        var donem = donemler.SingleOrDefault(d => d.Yil == yil);
        if (AcmaEngeli(yil, zaman.GetLocalNow().Year, donem, donemler.SingleOrDefault(d => d.Acik)) is { } engel) return engel;

        var yeniden = donem is not null;
        if (donem is null)
        {
            donem = new YazOkuluDonemi { Yil = yil, AcilmaZamani = zaman.GetUtcNow().UtcDateTime };
            _db.YazOkuluDonemleri.Add(donem);
        }
        donem.Acik = true;
        donem.KapanmaZamani = null;
        return await KaydetAsync(IslemTuru.YazOkuluDonemiAcildi, aktor, new { yil, yeniden });
    }

    public async Task<string?> KapatAsync(int donemId, DenetimAktoru aktor, CancellationToken iptal = default)
    {
        if (await _db.YazOkuluDonemleri.SingleOrDefaultAsync(d => d.Id == donemId, iptal) is not { } donem) return "Dönem bulunamadı.";
        if (!donem.Acik) return "Dönem zaten kapalı.";
        donem.Acik = false;
        donem.KapanmaZamani = zaman.GetUtcNow().UtcDateTime;
        return await KaydetAsync(IslemTuru.YazOkuluDonemiKapatildi, aktor, new { donem.Yil });
    }

    /// <summary>
    /// Dönemin sonuçlarını yayınlar (geri alınamaz) ve öğrencilere kendi sonuçlarını e-postayla gönderir. Kontrol ve yayın
    /// Serializable transaction'dadır; arada yeniden açılan görüş veya dönem yayına karışmaz.
    /// </summary>
    public async Task<YayinSonucu> YayinlaAsync(int donemId, DenetimAktoru aktor, CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(aktor.Id);
        _db.ChangeTracker.Clear();
        try
        {
            await using var islem = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, iptal);
            if (await _db.YazOkuluDonemleri.SingleOrDefaultAsync(d => d.Id == donemId, iptal) is not { } donem)
                return new YayinSonucu(["Dönem bulunamadı."], null);
            var durumlar = await _db.YazOkuluBasvurulari.Where(b => b.YazOkuluDonemiId == donemId).Select(b => b.Durum).ToListAsync(iptal);
            var engeller = YazOkuluGorusKurallari.YayinEngelleri(donem, durumlar);
            if (engeller.Count > 0) return new YayinSonucu(engeller, null);

            donem.SonucYayinlanmaZamani = zaman.GetUtcNow().UtcDateTime;
            donem.YayinlayanKullaniciId = aktor.Id;
            if (await KaydetAsync(IslemTuru.YazOkuluSonuclariYayinlandi, aktor,
                    new { donem.Yil, basvuruSayisi = durumlar.Count(d => d == YazOkuluBasvuruDurumu.GorusTamamlandi) }) is { } hata)
                return new YayinSonucu([hata], null);
            await islem.CommitAsync(iptal);
        }
        catch (Exception hata) when (SqlHatasi.KilitlenmeMi(hata))
        {
            _db.ChangeTracker.Clear();
            return new YayinSonucu([Cakisma], null);
        }
        return new YayinSonucu([], await EpostalariGonderAsync(donemId, iptal));
    }

    /// <summary>
    /// Yayınlanmış dönemde sonuç e-postası gitmemiş öğrencilere gönderir; "yeniden dene" düğmesi de bunu çağırır. Her
    /// gönderim ayrı kaydedilir, gönderilmiş e-posta yinelenmez.
    /// </summary>
    public async Task<EpostaGonderimSonucu> EpostalariGonderAsync(int donemId, CancellationToken iptal = default)
    {
        // Bekleyenler kilit alındıktan sonra okunur; ikinci bir istek aynı öğrenciye yeniden göndermez.
        using var kilit = GonderimKilidiAl(donemId);
        if (kilit is null) return new EpostaGonderimSonucu(0, 0, Suruyor: true);

        var bekleyenler = await BekleyenEpostaSorgusu(_db, donemId).ToListAsync(iptal);
        if (!posta.Hazir)
        {
            foreach (var b in bekleyenler) await SonucuYazAsync(b.Id, null, "E-posta sunucusu ayarlanmamış.", iptal);
            return new EpostaGonderimSonucu(0, bekleyenler.Count);
        }

        int gonderilen = 0, artArda = 0;
        foreach (var b in bekleyenler)
        {
            if (artArda == ArtArdaHataSiniri) break;
            if (string.IsNullOrWhiteSpace(b.Ogrenci.Email))
            {
                await SonucuYazAsync(b.Id, null, "Öğrencinin kayıtlı e-posta adresi yok.", iptal);
                continue;
            }
            try
            {
                var dersler = b.Kartlar.OrderBy(k => k.Sira)
                    .Select(k => new SonucPostaSatiri(k.DersKodu, k.DersAdi, k.KarsiUniversite, k.KarsiDersAdi, k.Gorus!.Value, k.Gerekce)).ToList();
                await posta.GonderAsync(b.Ogrenci.Email, SonucEpostasi.Konu(b.Donem.Yil), SonucEpostasi.Metin(b.Donem.Yil, b.Ogrenci.AdSoyad, dersler), iptal);
            }
            catch (Exception hata) when (!iptal.IsCancellationRequested)
            {
                // Hata iletisi alıcı adresini içerebilir; günlüğe ve kayda yalnızca türü yazılır.
                gunluk.LogWarning("Yaz okulu sonuç e-postası gönderilemedi: başvuru {BasvuruId}, {HataTuru}", b.Id, hata.GetType().Name);
                await SonucuYazAsync(b.Id, null, "E-posta gönderilemedi.", iptal);
                artArda++;
                continue;
            }
            artArda = 0;
            gonderilen++;
            // Giden e-posta, istek bu anda iptal edilse de gönderilmiş olarak kaydedilir.
            await SonucuYazAsync(b.Id, zaman.GetUtcNow().UtcDateTime, null, CancellationToken.None);
        }
        return new EpostaGonderimSonucu(gonderilen, bekleyenler.Count - gonderilen);
    }

    public static IQueryable<YazOkuluBasvurusu> BekleyenEpostaSorgusu(IntibakDbContext db, int donemId) =>
        db.YazOkuluBasvurulari.AsNoTracking().Include(b => b.Donem).Include(b => b.Ogrenci).Include(b => b.Kartlar)
            .Where(b => b.YazOkuluDonemiId == donemId && b.Donem.SonucYayinlanmaZamani != null
                        && b.Durum == YazOkuluBasvuruDurumu.GorusTamamlandi && b.SonucEpostasiZamani == null)
            .OrderBy(b => b.Id);

    /// <summary>Gönderim sonucunun yazılacağı satır. Hata yalnızca henüz gönderilmemiş kayda yazılır; gönderilmiş bilgisi silinmez.</summary>
    public static IQueryable<YazOkuluBasvurusu> SonucYazmaSorgusu(IntibakDbContext db, int basvuruId, bool hataYaziliyor) =>
        hataYaziliyor
            ? db.YazOkuluBasvurulari.Where(b => b.Id == basvuruId && b.SonucEpostasiZamani == null)
            : db.YazOkuluBasvurulari.Where(b => b.Id == basvuruId);

    private Task SonucuYazAsync(int basvuruId, DateTime? gonderilme, string? hata, CancellationToken iptal) =>
        SonucYazmaSorgusu(_db, basvuruId, hata is not null).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.SonucEpostasiZamani, gonderilme).SetProperty(b => b.SonucEpostasiHatasi, hata), iptal);

    private async Task<string?> KaydetAsync(IslemTuru tur, DenetimAktoru aktor, object ayrinti)
    {
        try
        {
            await denetim.YazAsync(tur, aktor, ayrinti);
            return null;
        }
        catch (Exception hata) when (hata is DbUpdateConcurrencyException || SqlHatasi.KilitlenmeMi(hata)
                                     || (hata is DbUpdateException guncelleme && SqlHatasi.BenzersizlikMi(guncelleme)))
        {
            _db.ChangeTracker.Clear();
            return Cakisma;
        }
    }
}
