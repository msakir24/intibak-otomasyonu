using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.YazOkulu;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Ogrenci.Controllers;

/// <summary>
/// Öğrencinin yaz okulu başvurusu (Yönerge Md. 17): genel bilgiler, almak istenen dersler, kontrol ve gönder; gönderilmiş
/// başvurunun ve yayınlanmış sonucun görüntülenmesi. Kayda erişim her istekte sunucuda denetlenir; başkasının kaydı için
/// "bulunamadı" döner. Modül kapalıyken bütün adresler 404'tür.
/// </summary>
[Area("Ogrenci")]
[Authorize(Policy = Politikalar.Ogrenci)]
[YazOkuluEtkin]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class YazOkuluController(
    UserManager<Kullanici> kullanicilar,
    IYazOkuluVerisi veri,
    YazOkuluBasvuruServisi basvurular,
    YazOkuluBelgeServisi belgeler,
    YazOkuluKuralAyarlari ayar,
    IAuthorizationService yetki) : Controller
{
    private const string Bildirim = "Bildirim";
    private const string Hata = "Hata";

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken iptal)
    {
        var liste = await veri.OgrencininBasvurulariAsync(KullaniciId, iptal);
        var donem = await veri.AcikDonemAsync(iptal);
        return View(new YazOkuluAnaViewModel
        {
            AcikDonemYili = donem?.Yil,
            DonemdeBasvuruVar = donem is not null && liste.Any(b => b.Donem.Yil == donem.Yil),
            ProfilDolu = await veri.ProfilVarMiAsync(KullaniciId, iptal),
            Basvurular = liste.Select(b => new YazBasvuruSatiri(b.Id, b.BasvuruNo, b.Donem.Yil, YazOkuluGorusKurallari.OgrenciyeDurum(b),
                b.Durum == YazOkuluBasvuruDurumu.Taslak, b.Kartlar.Count, b.GuncellenmeZamani)).ToList(),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Yeni(CancellationToken iptal)
    {
        // Giriş türü ve öğretim türü profilden geldiği için profil doldurulmadan başvuru açılmaz (muafiyetteki kural).
        if (!await veri.ProfilVarMiAsync(KullaniciId, iptal)) return HatayaDon(nameof(Index), null, "Önce profilinizi doldurun.");

        var (basvuru, hata) = await basvurular.TaslakAcAsync(KullaniciId, iptal);
        return basvuru is null
            ? HatayaDon(nameof(Index), null, hata!)
            : RedirectToAction(basvuru.Durum == YazOkuluBasvuruDurumu.Taslak ? nameof(Duzenle) : nameof(Sonuc), new { id = basvuru.Id });
    }

    // ---- 1. adım: genel bilgiler ve transkript ----

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id, CancellationToken iptal)
    {
        var (b, engel) = await TaslakAsync(id, iptal);
        return b is null ? engel! : View(GenelModeli(b, GenelFormu(b)));
    }

    [HttpPost]
    public async Task<IActionResult> Duzenle(int id, [Bind(Prefix = "Form")] YazGenelFormu form, CancellationToken iptal)
    {
        var (b, engel) = await DegistirilebilirTaslakAsync(id, nameof(Duzenle), iptal);
        if (b is null) return engel!;

        var girdi = new GenelBilgiGirdisi(form.StajDurumu, form.StajBaslangic, form.StajBitis, form.MezuniyetBeyani,
            SayiCoz(form.OncekiKredi, "Form.OncekiKredi"), SayiCoz(form.OncekiAkts, "Form.OncekiAkts"),
            SayiCoz(form.SuKredi, "Form.SuKredi"), SayiCoz(form.SuAkts, "Form.SuAkts"));
        if (ModelState.IsValid)
        {
            var hatalar = await basvurular.GenelBilgileriKaydetAsync(b, girdi, iptal);
            if (hatalar.Count == 0) return BildirimleDon(nameof(Duzenle), id, "Genel bilgiler kaydedildi.");
            if (Cakisti(hatalar)) return HatayaDon(nameof(Duzenle), id, hatalar[0]);
            HatalariEkle(hatalar);
        }
        return View(GenelModeli(b, form));
    }

    // ---- Belgeler: transkript 1. adımda, ders içerikleri 2. adımda ----

    // İstek sınırı 10 MB kuralının iki katıdır: biraz büyük dosya eyleme ulaşır ve anlaşılır ileti gösterilir.
    [HttpPost]
    [RequestSizeLimit(BelgeKurallari.YuklemeIstegiSiniri)]
    [RequestFormLimits(MultipartBodyLengthLimit = BelgeKurallari.YuklemeIstegiSiniri)]
    public async Task<IActionResult> BelgeYukle(int id, BelgeTuru tur, IFormFile? dosya, CancellationToken iptal)
    {
        var (b, engel) = await DegistirilebilirTaslakAsync(id, BelgeSayfasi(tur), iptal);
        if (b is null) return engel!;

        var hata = dosya is null
            ? "Yüklenecek dosyayı seçin."
            : await belgeler.YukleAsync(b, tur, dosya.FileName, dosya.Length, dosya.OpenReadStream, iptal);
        return hata is null
            ? BildirimleDon(BelgeSayfasi(tur), id, $"“{BelgeKurallari.GuvenliAd(dosya!.FileName)}” yüklendi.")
            : HatayaDon(BelgeSayfasi(tur), id, hata);
    }

    [HttpGet]
    public async Task<IActionResult> Belge(int id, int belgeId, CancellationToken iptal)
    {
        var belge = await veri.BelgeAsync(id, belgeId, iptal);
        if (belge is null || !(await yetki.AuthorizeAsync(User, belge, KayitIslemleri.Goruntule)).Succeeded) return NotFound();

        // İndirme olarak verilir ve türü tahmin ettirilmez; tarayıcı dosyayı bu uygulamanın sayfası gibi açmaz.
        Response.Headers.XContentTypeOptions = "nosniff";
        var akis = await belgeler.IndirmekIcinAcAsync(belge, DenetimAktoru.Oturum(User));
        return akis is null ? NotFound() : File(akis, "application/pdf", belge.OrijinalAd);
    }

    [HttpPost]
    public async Task<IActionResult> BelgeSil(int id, int belgeId, CancellationToken iptal)
    {
        var (b, engel) = await TaslakAsync(id, iptal);
        if (b is null) return engel!;
        if (await veri.BelgeAsync(id, belgeId, iptal) is not { } belge) return NotFound();
        if (YazOkuluFormKurallari.DonemEngeli(b.Donem) is not null) return RedirectToAction(BelgeSayfasi(belge.Tur), new { id });

        return await belgeler.SilAsync(belge, iptal) is { } hata
            ? HatayaDon(BelgeSayfasi(belge.Tur), id, hata)
            : BildirimleDon(BelgeSayfasi(belge.Tur), id, $"“{belge.OrijinalAd}” silindi.");
    }

    // ---- 2. adım: almak istenen dersler ----

    [HttpGet]
    public async Task<IActionResult> Dersler(int id, CancellationToken iptal)
    {
        var (b, engel) = await TaslakAsync(id, iptal);
        if (b is null) return engel!;
        if (!YazOkuluFormKurallari.GenelBilgilerTamamMi(b)) return RedirectToAction(nameof(Duzenle), new { id });

        var (kartlar, genel) = await KartlariHazirla(b, gorusGoster: false, iptal);
        return View(new YazDerslerViewModel
        {
            Yan = Yan(b, 2),
            Kartlar = kartlar,
            GenelKontroller = genel,
            DersSiniri = ayar.DonemSiniri(b.MezuniyetBeyani).Ders,
            KartEklenebilir = YazOkuluFormKurallari.KartEklenebilirMi(b.Kartlar.Count, b.MezuniyetBeyani, ayar),
            Icerikler = BelgeAlani(b, BelgeTuru.DersIcerigi, "Ders içeriği (PDF, en fazla 10 MB)", "Henüz ders içeriği yüklemediniz."),
            DonemEngeli = YazOkuluFormKurallari.DonemEngeli(b.Donem),
        });
    }

    [HttpGet]
    public async Task<IActionResult> Kart(int id, int? kartId, CancellationToken iptal)
    {
        var (b, engel) = await KartIcinTaslakAsync(id, kartId, iptal);
        if (b is null) return engel!;
        var form = kartId is null ? new YazKartFormu() : KartFormu(b.Kartlar.Single(k => k.Id == kartId));
        return View(await KartModeli(b, kartId, form, iptal));
    }

    /// <param name="ara">"Programı ara" düğmesi: hiçbir şey kaydedilmez, girilenler korunarak sonuçlar gösterilir.</param>
    [HttpPost]
    public async Task<IActionResult> Kart(int id, int? kartId, [Bind(Prefix = "Form")] YazKartFormu form, bool ara, CancellationToken iptal)
    {
        var (b, engel) = await KartIcinTaslakAsync(id, kartId, iptal);
        if (b is null) return engel!;
        if (ara) return View(await KartModeli(b, kartId, form, iptal));

        if (form.DersId is null) ModelState.AddModelError("Form.DersId", "Bölüm dersini seçin.");
        if (form.DersDurumu is null) ModelState.AddModelError("Form.DersDurumu", "Ders durumunu seçin.");
        var girdi = new KartGirdisi(form.DersId ?? 0, form.DersDurumu ?? default, form.MevcutNot, form.ProgramId, form.KarsiUniversite, form.KarsiProgram,
            form.KarsiDersKodu, form.KarsiDersAdi, SayiCoz(form.YerelKredi, "Form.YerelKredi"), SayiCoz(form.KarsiAkts, "Form.KarsiAkts"),
            form.KarsiOgretimDiliId, form.YazOkuluBaslangic, form.YazOkuluBitis, form.TakvimBaglantisi, form.IcerikBaglantisi, form.IcerikBelgeId);
        if (ModelState.IsValid)
        {
            var hatalar = await basvurular.KartKaydetAsync(b, kartId, girdi, iptal);
            if (hatalar.Count == 0) return BildirimleDon(nameof(Dersler), id, kartId is null ? "Ders eklendi." : "Ders güncellendi.");
            if (Cakisti(hatalar)) return HatayaDon(nameof(Dersler), id, hatalar[0]);
            HatalariEkle(hatalar);
        }
        return View(await KartModeli(b, kartId, form, iptal));
    }

    [HttpPost]
    public async Task<IActionResult> KartSil(int id, int kartId, CancellationToken iptal)
    {
        var (b, engel) = await DegistirilebilirTaslakAsync(id, nameof(Dersler), iptal);
        if (b is null) return engel!;
        var hatalar = await basvurular.KartSilAsync(b, kartId, iptal);
        return hatalar.Count == 0 ? BildirimleDon(nameof(Dersler), id, "Ders çıkarıldı.") : HatayaDon(nameof(Dersler), id, hatalar[0]);
    }

    // ---- 3. adım: kontrol ve gönder ----

    [HttpGet]
    public async Task<IActionResult> Gonder(int id, CancellationToken iptal)
    {
        var (b, engel) = await TaslakAsync(id, iptal);
        if (b is null) return engel!;
        if (!YazOkuluFormKurallari.GenelBilgilerTamamMi(b)) return RedirectToAction(nameof(Duzenle), new { id });
        return View(await GonderModeli(b, null, iptal));
    }

    [HttpPost]
    [ActionName(nameof(Gonder))]
    public async Task<IActionResult> GonderOnayla(int id, bool onay, CancellationToken iptal)
    {
        var (b, engel) = await DegistirilebilirTaslakAsync(id, nameof(Gonder), iptal);
        if (b is null) return engel!;
        if (!onay)
        {
            ModelState.AddModelError(nameof(onay), "Göndermek için bilgilerin doğruluğunu onaylayın.");
            return View(await GonderModeli(b, null, iptal));
        }

        var eksikler = await basvurular.GonderAsync(id, iptal);
        if (eksikler.Count == 0) return BildirimleDon(nameof(Sonuc), id, "Başvurunuz gönderildi. Sonuç, komisyonun ön değerlendirmesinden sonra bu sayfada yayınlanır.");
        if (Cakisti(eksikler)) return HatayaDon(nameof(Gonder), id, eksikler[0]);
        // Gönderim izlenen kayıtları bıraktı; sayfa kaydın güncel hâliyle gösterilir.
        (b, engel) = await TaslakAsync(id, iptal);
        return b is null ? engel! : View(await GonderModeli(b, eksikler, iptal));
    }

    [HttpPost]
    public async Task<IActionResult> Sil(int id, bool onay, CancellationToken iptal)
    {
        var (b, engel) = await TaslakAsync(id, iptal);
        if (b is null) return engel!;
        if (!onay) return HatayaDon(nameof(Duzenle), id, "Taslağı silmek için onay kutusunu işaretleyin.");
        var hatalar = await basvurular.TaslagiSilAsync(b, iptal);
        return hatalar.Count == 0 ? BildirimleDon(nameof(Index), null, "Taslak silindi.") : HatayaDon(nameof(Duzenle), id, hatalar[0]);
    }

    // ---- Gönderilmiş başvuru ve sonuç ----

    [HttpGet]
    public async Task<IActionResult> Sonuc(int id, CancellationToken iptal)
    {
        var b = await veri.BasvuruAsync(id, iptal);
        if (b is null || !(await yetki.AuthorizeAsync(User, b, KayitIslemleri.OgrenciDuzenle)).Succeeded) return NotFound();
        if (b.Durum == YazOkuluBasvuruDurumu.Taslak) return RedirectToAction(nameof(Duzenle), new { id });

        var sonucVar = YazOkuluGorusKurallari.OgrenciyeGorunurMu(b);
        var (kartlar, genel) = await KartlariHazirla(b, sonucVar, iptal);
        return View(new YazSonucViewModel
        {
            Id = b.Id,
            BasvuruNo = b.BasvuruNo,
            Yil = b.Donem.Yil,
            Durum = YazOkuluGorusKurallari.OgrenciyeDurum(b),
            SonucVar = sonucVar,
            GonderilmeZamani = b.GonderilmeZamani,
            Genel = YazOkuluGorunumu.GenelBilgiler(b),
            Kartlar = kartlar,
            GenelKontroller = genel,
            Belgeler = YazOkuluGorunumu.Belgeler(b),
        });
    }

    // ---- Yardımcılar ----

    private string KullaniciId => kullanicilar.GetUserId(User)
        ?? throw new InvalidOperationException("Oturumda kullanıcı kimliği yok.");

    /// <summary>Değiştirilebilecek kayıt. Kayıt yoksa veya başkasınınsa 404; gönderilmişse salt okunur sayfaya yönlendirme.</summary>
    private async Task<(YazOkuluBasvurusu? Basvuru, IActionResult? Engel)> TaslakAsync(int id, CancellationToken iptal)
    {
        var b = await veri.BasvuruAsync(id, iptal);
        if (b is null || !(await yetki.AuthorizeAsync(User, b, KayitIslemleri.OgrenciDuzenle)).Succeeded) return (null, NotFound());
        return b.Durum == YazOkuluBasvuruDurumu.Taslak ? (b, null) : (null, RedirectToAction(nameof(Sonuc), new { id }));
    }

    /// <summary>
    /// Yazma işlemleri için: dönem kapalı veya sonuçlar yayınlanmışsa, açıklamayı gösteren salt okunur sayfaya yönlendirme.
    /// Görüntüleme ve taslağı silme <see cref="TaslakAsync"/> ile sürer.
    /// </summary>
    private async Task<(YazOkuluBasvurusu? Basvuru, IActionResult? Engel)> DegistirilebilirTaslakAsync(int id, string donus, CancellationToken iptal)
    {
        var (b, engel) = await TaslakAsync(id, iptal);
        return b is not null && YazOkuluFormKurallari.DonemEngeli(b.Donem) is not null ? (null, RedirectToAction(donus, new { id })) : (b, engel);
    }

    private async Task<(YazOkuluBasvurusu? Basvuru, IActionResult? Engel)> KartIcinTaslakAsync(int id, int? kartId, CancellationToken iptal)
    {
        var (b, engel) = await DegistirilebilirTaslakAsync(id, nameof(Dersler), iptal);
        if (b is null) return (null, engel);
        if (!YazOkuluFormKurallari.GenelBilgilerTamamMi(b)) return (null, RedirectToAction(nameof(Duzenle), new { id }));
        if (kartId is not null) return b.Kartlar.Any(k => k.Id == kartId) ? (b, null) : (null, NotFound());
        return YazOkuluFormKurallari.KartEklenebilirMi(b.Kartlar.Count, b.MezuniyetBeyani, ayar)
            ? (b, null)
            : (null, HatayaDon(nameof(Dersler), id, $"En fazla {ayar.DonemSiniri(b.MezuniyetBeyani).Ders} ders seçebilirsiniz; yeni ders eklenemez."));
    }

    private static string BelgeSayfasi(BelgeTuru tur) => tur == BelgeTuru.DersIcerigi ? nameof(Dersler) : nameof(Duzenle);

    private static bool Cakisti(IReadOnlyList<string> hatalar) => hatalar.Contains(YazOkuluBasvuruServisi.Cakisma);

    private void HatalariEkle(IEnumerable<string> hatalar)
    {
        foreach (var h in hatalar) ModelState.AddModelError("", h);
    }

    private RedirectToActionResult BildirimleDon(string eylem, int? id, string ileti)
    {
        TempData[Bildirim] = ileti;
        return RedirectToAction(eylem, new { id });
    }

    private RedirectToActionResult HatayaDon(string eylem, int? id, string ileti)
    {
        TempData[Hata] = ileti;
        return RedirectToAction(eylem, new { id });
    }

    // Metin kültürden bağımsız ayrıştırılır: tr-TR bağlayıcı "4.5" değerini 45 okuyabilirdi.
    private decimal? SayiCoz(string? metin, string alan)
    {
        var (deger, hata) = DersKurallari.KrediAktsCoz(metin);
        if (hata is not null) ModelState.AddModelError(alan, hata);
        return deger;
    }

    private static string? Yaz(decimal? deger) => deger is { } d ? YazOkuluGorunumu.Sayi(d) : null;

    private static YazBelgeAlani BelgeAlani(YazOkuluBasvurusu b, BelgeTuru tur, string etiket, string bosMetni) =>
        new(b.Id, tur, etiket, bosMetni, YazOkuluGorunumu.Belgeler(b).Where(d => d.Tur == tur).ToList(),
            b.Belgeler.Count < BelgeKurallari.EnFazlaBelgeSayisi, YazOkuluFormKurallari.DonemEngeli(b.Donem) is not null);

    private BasvuruYanModeli Yan(YazOkuluBasvurusu b, int acikAdim)
    {
        var genelTamam = YazOkuluFormKurallari.GenelBilgilerTamamMi(b);
        var birinciTamam = genelTamam && b.Belgeler.Any(d => d.Tur == BelgeTuru.Transkript);
        var ikinciTamam = genelTamam && b.Kartlar.Count > 0 && b.Kartlar.Count <= ayar.DonemSiniri(b.MezuniyetBeyani).Ders;
        string? Eylem(string ad) => genelTamam ? ad : null;
        BasvuruAdimDurumu Durum(int no, bool tamam) =>
            tamam ? BasvuruAdimDurumu.Tamamlandi : acikAdim == no ? BasvuruAdimDurumu.Simdiki : BasvuruAdimDurumu.Baslanmadi;

        return new BasvuruYanModeli(b.Id, b.BasvuruNo, b.OlusturulmaZamani, b.GuncellenmeZamani,
            [
                new(1, "Genel bilgiler", birinciTamam ? BasvuruAdimDurumu.Tamamlandi : BasvuruAdimDurumu.Simdiki, nameof(Duzenle)),
                new(2, "Almak istenen dersler", Durum(2, ikinciTamam), Eylem(nameof(Dersler))),
                new(3, "Kontrol ve gönder", Durum(3, false), Eylem(nameof(Gonder))),
            ],
            acikAdim);
    }

    private static YazGenelFormu GenelFormu(YazOkuluBasvurusu b) => new()
    {
        StajDurumu = b.StajDurumu,
        StajBaslangic = b.StajBaslangic,
        StajBitis = b.StajBitis,
        MezuniyetBeyani = b.MezuniyetBeyani,
        OncekiKredi = Yaz(b.OncekiYazOkuluKredi),
        OncekiAkts = Yaz(b.OncekiYazOkuluAkts),
        SuKredi = Yaz(b.SuYazOkuluKredi),
        SuAkts = Yaz(b.SuYazOkuluAkts),
    };

    private YazGenelViewModel GenelModeli(YazOkuluBasvurusu b, YazGenelFormu form) => new()
    {
        Yan = Yan(b, 1),
        Yil = b.Donem.Yil,
        GirisTuru = YazOkuluGorunumu.GirisTuru(b),
        OgretimTuru = YazOkuluGorunumu.OgretimTuru(b),
        YerlestigiYil = YazOkuluGorunumu.YerlestigiYil(b),
        TabanPuan = YazOkuluGorunumu.TabanPuan(b),
        EsasDogrulanmali = YazOkuluOnKontrolleri.EsasDogrulanmaliMi(b),
        DersSiniri = (ayar.DonemSiniri(false).Ders, ayar.DonemSiniri(true).Ders),
        Transkript = BelgeAlani(b, BelgeTuru.Transkript, "Güncel transkript (PDF, en fazla 10 MB)", "Henüz transkript yüklemediniz."),
        Form = form,
        DonemEngeli = YazOkuluFormKurallari.DonemEngeli(b.Donem),
    };

    private static YazKartFormu KartFormu(YazOkuluDersKarti k) => new()
    {
        DersId = k.DersId,
        DersDurumu = k.DersDurumu,
        MevcutNot = k.MevcutNot,
        ProgramId = k.OsymProgramPuaniId,
        KarsiUniversite = k.OgrenciBeyani ? k.KarsiUniversite : null,
        KarsiProgram = k.OgrenciBeyani ? k.KarsiProgram : null,
        KarsiDersKodu = k.KarsiDersKodu,
        KarsiDersAdi = k.KarsiDersAdi,
        YerelKredi = Yaz(k.YerelKredi),
        KarsiAkts = Yaz(k.KarsiAkts),
        KarsiOgretimDiliId = k.KarsiOgretimDiliId,
        YazOkuluBaslangic = k.YazOkuluBaslangic,
        YazOkuluBitis = k.YazOkuluBitis,
        TakvimBaglantisi = k.TakvimBaglantisi,
        IcerikBaglantisi = k.IcerikBaglantisi,
        IcerikBelgeId = k.IcerikBelgeId,
    };

    private async Task<YazKartViewModel> KartModeli(YazOkuluBasvurusu b, int? kartId, YazKartFormu form, CancellationToken iptal)
    {
        List<OsymProgramSecenegi> programlar = [];
        string? ileti = null;
        if (b.PuanSinavi is null) ileti = "Program aranabilmesi için profilinizde giriş türü bulunmalıdır. Üniversite ve programı elle yazabilirsiniz.";
        else if (!string.IsNullOrWhiteSpace(form.Arama) && form.Arama.Length <= 100)
        {
            programlar.AddRange(await veri.ProgramAraAsync(b, form.Arama, iptal));
            ileti = programlar.Count switch
            {
                0 => $"Aramaya uyan program bulunamadı. En az {OsymTabanPuanServisi.AramaEnKisa} harf yazın veya üniversite ve programı elle girin.",
                OsymTabanPuanServisi.AramaEnFazla => $"İlk {OsymTabanPuanServisi.AramaEnFazla} program gösteriliyor; aramayı daraltabilirsiniz.",
                var n => $"{n} program bulundu.",
            };
        }
        if (form.ProgramId is { } secili && programlar.All(p => p.Id != secili) && await veri.ProgramAsync(secili, iptal) is { } program)
            programlar.Insert(0, program);

        return new YazKartViewModel
        {
            Yan = Yan(b, 2),
            KartId = kartId,
            Form = form,
            Dersler = await veri.DerslerAsync(b.MufredatId, iptal),
            Diller = await veri.OgretimDilleriAsync(iptal),
            IcerikBelgeleri = b.Belgeler.Where(d => d.Tur == BelgeTuru.DersIcerigi).Select(d => (d.Id, d.OrijinalAd)).ToList(),
            Programlar = programlar.Select(YazOkuluGorunumu.Program).ToList(),
            AramaIletisi = ileti,
        };
    }

    private async Task<YazGonderViewModel> GonderModeli(YazOkuluBasvurusu b, IReadOnlyList<string>? eksikler, CancellationToken iptal)
    {
        var (kartlar, genel) = await KartlariHazirla(b, gorusGoster: false, iptal);
        return new YazGonderViewModel
        {
            Yan = Yan(b, 3),
            Genel = YazOkuluGorunumu.GenelBilgiler(b),
            Kartlar = kartlar,
            GenelKontroller = genel,
            Belgeler = YazOkuluGorunumu.Belgeler(b).Select(d => $"{d.TurAdi}: {d.Ad}").ToList(),
            Eksikler = eksikler ?? await veri.EksiklerAsync(b, iptal),
            DonemEngeli = YazOkuluFormKurallari.DonemEngeli(b.Donem),
        };
    }

    private async Task<(IReadOnlyList<YazKartGorunumu> Kartlar, YazKontrolGorunumu Genel)> KartlariHazirla(YazOkuluBasvurusu b, bool gorusGoster,
        CancellationToken iptal)
    {
        var kontroller = await veri.OnKontrollerAsync(b.Id, iptal);
        return (YazOkuluGorunumu.Kartlar(b, kontroller, await veri.OgretimDilleriAsync(iptal), gorusGoster), YazOkuluGorunumu.GenelKontroller(kontroller));
    }
}
