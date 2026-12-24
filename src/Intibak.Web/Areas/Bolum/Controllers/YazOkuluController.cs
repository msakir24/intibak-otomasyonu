using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.YazOkulu;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

/// <summary>
/// Yaz okulu başvurularının komisyon ekranları (Yönerge Md. 18–20): dönemler, gönderilmiş başvurular, ders bazında görüş,
/// sonuç yayını ve listeler. Panele giren her rol görüntüler; görüşü komisyon girer, dönemi yalnızca komisyon başkanı
/// yönetir (Karar Y-8, geçici). Modül kapalıyken bütün adresler 404'tür.
/// </summary>
[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[YazOkuluEtkin]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class YazOkuluController(
    IYazOkuluVerisi veri,
    YazOkuluGorusServisi gorusler,
    YazOkuluDonemServisi donemler,
    YazOkuluSonucListesiServisi listeler,
    YazOkuluBelgeServisi belgeler,
    YazOkuluKuralAyarlari ayar,
    IAuthorizationService yetki,
    IDenetimKaydi denetim,
    TimeProvider zaman) : Controller
{
    private const string Bildirim = "Bildirim";
    private const string Hata = "Hata";

    // ---- Dönemler ----

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Index(CancellationToken iptal)
    {
        var liste = await veri.DonemlerAsync(iptal);
        var buYil = zaman.GetLocalNow().Year;
        return View(new YazPanelDonemlerViewModel
        {
            Donemler = liste.Select(d => new YazPanelDonemSatiri
            {
                Ozet = d,
                Durum = d.SonucYayinlanmaZamani is { } yayin ? $"Sonuçlar yayınlandı · {TurkiyeZamani.Tarih(yayin)}" : d.Acik ? "Başvuruya açık" : "Başvuruya kapalı",
                YayinEngelleri = d.SonucYayinlanmaZamani is null ? YayinEngelleri(d) : [],
            }).ToList(),
            AcilabilirYillar = liste.Any(d => d.Acik)
                ? []
                : new[] { buYil, buYil + 1 }.Select(y => (short)y).Where(y => !liste.Any(d => d.Yil == y && d.SonucYayinlanmaZamani is not null)).ToList(),
            DonemYonetebilir = await Yetkili(Politikalar.KuralAyarlari),
        });
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.KuralAyarlari)]
    public async Task<IActionResult> DonemAc(short yil, CancellationToken iptal)
    {
        if (!ModelState.IsValid) return BadRequest();
        return Sonuc(await donemler.AcAsync(yil, DenetimAktoru.Oturum(User), iptal), $"{yil} yaz okulu dönemi başvuruya açıldı.");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.KuralAyarlari)]
    public async Task<IActionResult> DonemKapat(int id, CancellationToken iptal) =>
        Sonuc(await donemler.KapatAsync(id, DenetimAktoru.Oturum(User), iptal), "Dönem başvuruya kapatıldı.");

    [HttpPost]
    [Authorize(Policy = Politikalar.KuralAyarlari)]
    public async Task<IActionResult> Yayinla(int id, bool onay, CancellationToken iptal)
    {
        if (!onay) return Sonuc("Sonuçları yayınlamak için onay kutusunu işaretleyin.", "");
        var sonuc = await donemler.YayinlaAsync(id, DenetimAktoru.Oturum(User), iptal);
        return sonuc.Basarili
            ? Sonuc(null, $"Sonuçlar yayınlandı. {EpostaOzeti(sonuc.Eposta!)}")
            : Sonuc(string.Join(' ', sonuc.Hatalar), "");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.KuralAyarlari)]
    public async Task<IActionResult> EpostaGonder(int id, CancellationToken iptal)
    {
        await denetim.YazAsync(IslemTuru.SonucEpostalariElleYenidenGonderildi, DenetimAktoru.Oturum(User), new { donemId = id });
        return Sonuc(null, EpostaOzeti(await donemler.EpostalariGonderAsync(id, iptal)));
    }

    // Liste her istekte üretilir ve indirme işlem kaydına yazılır. Maskesiz liste yalnızca açıkça istenirse verilir.
    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> SonucListesi(int donem, bool maskeli = true, ListeBicimi bicim = ListeBicimi.Pdf, CancellationToken iptal = default)
    {
        if (!ModelState.IsValid) return BadRequest();
        var (dosya, hata) = await listeler.IndirAsync(donem, maskeli, bicim, DenetimAktoru.Oturum(User), iptal);
        if (dosya is null) return Sonuc(hata, "");
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(dosya.Icerik, dosya.IcerikTuru, dosya.DosyaAdi);
    }

    // ---- Başvurular ----

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Basvurular(int donem, CancellationToken iptal)
    {
        if ((await veri.DonemlerAsync(iptal)).SingleOrDefault(d => d.Id == donem) is not { } d) return NotFound();
        return View(new YazPanelListeViewModel
        {
            DonemId = d.Id,
            Yil = d.Yil,
            Yayinlandi = d.SonucYayinlanmaZamani is not null,
            Satirlar = await veri.ListeAsync(donem, iptal),
        });
    }

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Ayrinti(int id, CancellationToken iptal)
    {
        var b = await veri.GonderilmisAsync(id, iptal);
        if (b is null || !(await yetki.AuthorizeAsync(User, b, KayitIslemleri.Goruntule)).Succeeded) return NotFound();
        return View(await AyrintiModeli(b, KayitliForm(b), [], iptal));
    }

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Belge(int id, int belgeId, CancellationToken iptal)
    {
        var belge = await veri.BelgeAsync(id, belgeId, iptal);
        if (belge is null || !(await yetki.AuthorizeAsync(User, belge, KayitIslemleri.Goruntule)).Succeeded) return NotFound();

        Response.Headers.XContentTypeOptions = "nosniff";
        var akis = await belgeler.IndirmekIcinAcAsync(belge, DenetimAktoru.Oturum(User));
        return akis is null ? NotFound() : File(akis, "application/pdf", belge.OrijinalAd);
    }

    /// <summary>Bütün kartların görüşlerini kaydeder; "Kaydet ve tamamla" düğmesinde ardından değerlendirmeyi de tamamlar.</summary>
    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> GorusKaydet(int id, YazGorusFormu form, CancellationToken iptal)
    {
        var b = await veri.GonderilmisAsync(id, iptal);
        if (b is null || !(await yetki.AuthorizeAsync(User, b, KayitIslemleri.Degerlendir)).Succeeded) return NotFound();
        var kodlar = b.Kartlar.ToDictionary(k => k.Id, k => k.DersKodu);
        if (!ModelState.IsValid || !SurumCoz(form.SurumDamgasi, out var surum) || form.Kartlar.Any(k => !kodlar.ContainsKey(k.KartId))) return BadRequest();
        if (YazOkuluGorusKurallari.DuzenlemeEngeli(b) is { } engel) return AyrintiyaDon(id, engel, "");

        var girilenler = form.Kartlar.Select(k => new KartGorusu(k.KartId, k.Gorus, k.Gerekce, k.IcerikDegerlendirildi)).ToList();
        IReadOnlyList<string> hatalar = girilenler.SelectMany(g => YazOkuluGorusKurallari.Hatalar(kodlar[g.KartId], g, ayar)).ToList();
        if (hatalar.Count == 0)
        {
            var aktor = DenetimAktoru.Oturum(User);
            var kayit = await gorusler.GorusKaydetAsync(id, surum, aktor, girilenler, iptal);
            if (kayit.Hatalar.Count == 0)
            {
                if (!form.Tamamla) return AyrintiyaDon(id, null, "Görüşler kaydedildi.");
                var tamamlama = await gorusler.TamamlaAsync(id, kayit.YeniSurum!, aktor, iptal);
                return tamamlama.Hatalar.Count == 0
                    ? AyrintiyaDon(id, null, "Görüşler kaydedildi ve değerlendirme tamamlandı. Sonuç, dönem yayınlanınca öğrenciye görünür.")
                    : AyrintiyaDon(id, "Görüşler kaydedildi ancak değerlendirme tamamlanamadı. " + string.Join(' ', tamamlama.Hatalar), "");
            }
            // Başka bir üye araya girdiyse güncel hâli gösterilir; onun girdiği görüşün üstüne yazılmaz.
            if (kayit.Hatalar.Contains(YazOkuluGorusKurallari.Cakisma)) return AyrintiyaDon(id, YazOkuluGorusKurallari.Cakisma, "");
            hatalar = kayit.Hatalar;
        }
        return View(nameof(Ayrinti), await AyrintiModeli(b, form, hatalar, iptal));
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> YenidenAc(int id, string? surumDamgasi, CancellationToken iptal)
    {
        var b = await veri.GonderilmisAsync(id, iptal);
        if (b is null || !(await yetki.AuthorizeAsync(User, b, KayitIslemleri.Degerlendir)).Succeeded) return NotFound();
        if (!SurumCoz(surumDamgasi, out var surum)) return BadRequest();
        if (YazOkuluGorusKurallari.YenidenAcmaEngeli(b) is { } engel) return AyrintiyaDon(id, engel, "");
        var sonuc = await gorusler.YenidenAcAsync(id, surum, DenetimAktoru.Oturum(User), iptal);
        return AyrintiyaDon(id, sonuc.Hatalar.FirstOrDefault(), "Değerlendirme yeniden açıldı.");
    }

    // ---- Yardımcılar ----

    private async Task<bool> Yetkili(string politika) => (await yetki.AuthorizeAsync(User, politika)).Succeeded;

    // Yayın düğmesi yalnızca gerçekten yayınlanabilecekse gösterilir; kural servistekiyle aynıdır ve yayında yeniden denetlenir.
    private static IReadOnlyList<string> YayinEngelleri(YazOkuluDonemOzeti d) => YazOkuluGorusKurallari.YayinEngelleri(
        new YazOkuluDonemi { Yil = d.Yil, Acik = d.Acik, SonucYayinlanmaZamani = d.SonucYayinlanmaZamani },
        [.. Enumerable.Repeat(YazOkuluBasvuruDurumu.Gonderildi, d.BekleyenSayisi),
         .. Enumerable.Repeat(YazOkuluBasvuruDurumu.GorusTamamlandi, d.TamamlananSayisi)]);

    private static string EpostaOzeti(EpostaGonderimSonucu e) => e switch
    {
        { Suruyor: true } => "Bu dönemin e-postaları şu an gönderiliyor. Birazdan sayfayı yenileyip başvuru listesinden kontrol edin.",
        { Gonderilen: 0, Kalan: 0 } => "Gönderilecek e-posta yok.",
        { Kalan: 0 } => $"{e.Gonderilen} öğrenciye e-posta gönderildi.",
        _ => $"{e.Gonderilen} öğrenciye e-posta gönderildi, {e.Kalan} öğrenciye gönderilemedi. Nedeni başvuru listesindedir; yeniden deneyebilirsiniz.",
    };

    private static bool SurumCoz(string? kodlanmis, out byte[] surum)
    {
        surum = new byte[8];
        return kodlanmis is not null && Convert.TryFromBase64String(kodlanmis, surum, out var uzunluk) && uzunluk == 8;
    }

    private RedirectToActionResult Sonuc(string? hata, string bildirim)
    {
        TempData[hata is null ? Bildirim : Hata] = hata ?? bildirim;
        return RedirectToAction(nameof(Index));
    }

    private RedirectToActionResult AyrintiyaDon(int id, string? hata, string bildirim)
    {
        TempData[hata is null ? Bildirim : Hata] = hata ?? bildirim;
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    private static YazGorusFormu KayitliForm(YazOkuluBasvurusu b) => new()
    {
        SurumDamgasi = Convert.ToBase64String(b.SurumDamgasi),
        Kartlar = b.Kartlar.Select(k => new YazGorusSatirFormu
        {
            KartId = k.Id, Gorus = k.Gorus, Gerekce = k.Gerekce, IcerikDegerlendirildi = k.IcerikEsdegerligiDegerlendirildi,
        }).ToList(),
    };

    private async Task<YazPanelAyrintiViewModel> AyrintiModeli(YazOkuluBasvurusu b, YazGorusFormu form, IReadOnlyList<string> hatalar, CancellationToken iptal)
    {
        var kontroller = await veri.OnKontrollerAsync(b.Id, iptal);
        var kartlar = YazOkuluGorunumu.Kartlar(b, kontroller, await veri.OgretimDilleriAsync(iptal), gorusGoster: true, gerekceOner: true);
        var komisyon = (await yetki.AuthorizeAsync(User, b, KayitIslemleri.Degerlendir)).Succeeded;
        var engel = YazOkuluGorusKurallari.DuzenlemeEngeli(b);
        var (durum, sinif) = YazOkuluGorunumu.PanelDurumu(b.Durum, b.Kartlar.Count(k => k.Gorus is not null));
        return new YazPanelAyrintiViewModel
        {
            Id = b.Id,
            DonemId = b.YazOkuluDonemiId,
            Yil = b.Donem.Yil,
            BasvuruNo = b.BasvuruNo,
            OgrenciNo = b.Ogrenci.UserName!,
            AdSoyad = b.Ogrenci.AdSoyad,
            Durum = durum,
            DurumSinifi = sinif,
            GonderilmeZamani = b.GonderilmeZamani,
            Genel = YazOkuluGorunumu.GenelBilgiler(b),
            Kartlar = kartlar,
            GenelKontroller = YazOkuluGorunumu.GenelKontroller(kontroller),
            Belgeler = YazOkuluGorunumu.Belgeler(b),
            SurumDamgasi = Convert.ToBase64String(b.SurumDamgasi),
            Duzenlenebilir = komisyon && engel is null,
            YenidenAcilabilir = komisyon && YazOkuluGorusKurallari.YenidenAcmaEngeli(b) is null,
            DuzenlemeEngeli = engel,
            Hatalar = hatalar,
            Form = new YazGorusFormu
            {
                SurumDamgasi = form.SurumDamgasi,
                Kartlar = kartlar.Select(k => form.Kartlar.FirstOrDefault(f => f.KartId == k.Id) ?? new YazGorusSatirFormu { KartId = k.Id }).ToList(),
            },
        };
    }
}
