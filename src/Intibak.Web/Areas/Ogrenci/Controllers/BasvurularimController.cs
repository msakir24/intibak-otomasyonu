using System.Globalization;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.Ciktilar;
using Intibak.Web.Services.YazOkulu;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Ogrenci.Controllers;

/// <summary>
/// Öğrencinin muafiyet başvurusu: listeleme, taslak açma, dört adım ve taslağı silme.
/// 2. adımda belgeler ve dersler, 3. adımda muafiyet talebi, 4. adımda kontrol ve gönderim (Md. 8–10).
/// Kayda erişim her istekte sunucuda denetlenir; başkasının kaydı için "bulunamadı" döner (kaydın varlığı açığa çıkmaz).
/// </summary>
[Area("Ogrenci")]
[Authorize(Policy = Politikalar.Ogrenci)]
public class BasvurularimController(
    UserManager<Kullanici> kullanicilar,
    BasvuruServisi basvurular,
    OgrenciProfiliServisi profiller,
    BelgeServisi belgeler,
    DersServisi dersler,
    IAuthorizationService yetki,
    TimeProvider zaman) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var basvuru = await basvurular.OgrencininBasvurusuAsync(KullaniciId);
        return View(new BasvurularimViewModel
        {
            Muafiyet = basvuru is null
                ? null
                : new BasvuruSatiriViewModel(
                    basvuru.Id,
                    basvuru.BasvuruNo,
                    BasvuruKurallari.OgrenciyeDurum(basvuru.Durum),
                    basvuru.Durum == BasvuruDurumu.Taslak,
                    basvuru.Donem is { } d ? BasvuruKurallari.DonemAdi(d.AkademikYil, d.Tur) : null,
                    basvuru.OlusturulmaZamani,
                    basvuru.GuncellenmeZamani),
        });
    }

    [HttpGet]
    public async Task<IActionResult> Yeni()
    {
        // Eğitim süresince bir başvuru: varsa yenisi açılmaz, mevcut olana gidilir.
        if (await basvurular.OgrencininBasvurusuAsync(KullaniciId) is { } mevcut)
        {
            return mevcut.Durum == BasvuruDurumu.Taslak
                ? RedirectToAction(nameof(Duzenle), new { id = mevcut.Id })
                : RedirectToAction(nameof(Index));
        }
        return View(new YeniBasvuruViewModel { ProfilDolu = await profiller.GetirAsync(KullaniciId) is not null });
    }

    [HttpPost]
    [ActionName(nameof(Yeni))]
    public async Task<IActionResult> YeniOlustur()
    {
        // Kayıt şekli ve öğretim türü profilden geldiği için profil doldurulmadan başvuru açılmaz.
        if (await profiller.GetirAsync(KullaniciId) is null)
        {
            return RedirectToAction(nameof(Yeni));
        }
        var basvuru = await basvurular.TaslakAcAsync(KullaniciId);
        return RedirectToAction(nameof(Duzenle), new { id = basvuru.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        return View(await DuzenleModeli(basvuru, new KayitBilgileriFormu
        {
            GeldigiUniversite = basvuru.GeldigiUniversite,
            GeldigiFakulteProgram = basvuru.GeldigiFakulteProgram,
        }));
    }

    [HttpPost]
    public async Task<IActionResult> Duzenle(int id, [Bind(Prefix = "Form")] KayitBilgileriFormu form)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        var universite = form.GeldigiUniversite?.Trim();
        var program = form.GeldigiFakulteProgram?.Trim();
        if (!ModelState.IsValid || string.IsNullOrEmpty(universite) || string.IsNullOrEmpty(program))
        {
            return View(await DuzenleModeli(basvuru, form));
        }

        await basvurular.KayitBilgileriniKaydetAsync(basvuru, universite, program);
        TempData["TaslakKaydedildi"] = true;
        return RedirectToAction(nameof(Duzenle), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Sil(int id, bool onay)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));
        if (!onay)
        {
            TempData["SilmeOnayiGerekli"] = true;
            return RedirectToAction(nameof(Duzenle), new { id });
        }

        await basvurular.TaslagiSilAsync(basvuru);
        TempData["TaslakSilindi"] = true;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Menüdeki yaz okulu girişi: modül açıksa gerçek sayfaya gider, kapalıysa hazırlanıyor sayfası gösterilir.</summary>
    public IActionResult YazOkulu([FromServices] YazOkuluModulu modul) => modul.Etkin
        ? RedirectToAction(nameof(YazOkuluController.Index), "YazOkulu")
        : View("Hazirlaniyor", new HazirlaniyorViewModel(
            "Yaz okulu başvurusu",
            "Başka üniversiteden yaz okulunda ders alma talebi üç adımda (genel bilgiler, almak istenen dersler, kontrol ve gönder) burada oluşturulacak.",
            "Yaz okulu başvurusu henüz açık değil"));

    private string KullaniciId => kullanicilar.GetUserId(User)
        ?? throw new InvalidOperationException("Oturumda kullanıcı kimliği yok.");

    // Kayıt yoksa ya da kullanıcı kaydın sahibi değilse null (ikisi de "bulunamadı" olarak döner).
    private async Task<MuafiyetBasvurusu?> DuzenlenecekBasvuruAsync(int id)
    {
        var basvuru = await basvurular.GetirAsync(id);
        if (basvuru is null) return null;
        var sonuc = await yetki.AuthorizeAsync(User, basvuru, KayitIslemleri.OgrenciDuzenle);
        return sonuc.Succeeded ? basvuru : null;
    }

    private async Task<BasvuruDuzenleViewModel> DuzenleModeli(MuafiyetBasvurusu basvuru, KayitBilgileriFormu form)
    {
        var profil = await profiller.GetirAsync(basvuru.OgrenciKullaniciId);
        return new BasvuruDuzenleViewModel
        {
            Yan = await YanModeli(basvuru, acikAdim: 1),
            KayitSekli = profil is null ? "Profilde girilmemiş" : OgrenciProfiliKurallari.Ad(profil.GirisTuru),
            OgretimTuru = profil is null ? "Profilde girilmemiş" : OgrenciProfiliKurallari.Ad(profil.OgretimTuru),
            Form = form,
        };
    }

    // Adımlar 1. adım tamamlanınca açılır. Bir adım "tamamlandı" sayılması için o adımın gönderim eksiği kalmamalıdır;
    // asıl denetim gönderimde GonderimKontrolu ile yapılır.
    private async Task<BasvuruYanModeli> YanModeli(MuafiyetBasvurusu basvuru, int acikAdim)
    {
        var birinciTamam = BirinciAdimTamam(basvuru);
        var girdi = await basvurular.GonderimGirdisiAsync(basvuru);
        var eksikler = GonderimKontrolu.Eksikler(girdi);
        var ikinciTamam = girdi.Belgeler.Any(b => b.Tur == BelgeTuru.Transkript) && girdi.Dersler.Count > 0;
        var ucuncuTamam = girdi.TalepTuru is not null && !eksikler.Any(e => e.StartsWith("3. adım", StringComparison.Ordinal));

        BasvuruAdimDurumu Durum(int no, bool tamam, bool basladi) =>
            !birinciTamam && no > 1 ? BasvuruAdimDurumu.Baslanmadi
            : tamam ? BasvuruAdimDurumu.Tamamlandi
            : basladi || acikAdim == no ? BasvuruAdimDurumu.Simdiki
            : BasvuruAdimDurumu.Baslanmadi;

        string? Eylem(string ad) => birinciTamam ? ad : null;

        return new BasvuruYanModeli(
            basvuru.Id,
            basvuru.BasvuruNo,
            basvuru.OlusturulmaZamani,
            basvuru.GuncellenmeZamani,
            [
                new(1, "Kayıt bilgileri", birinciTamam ? BasvuruAdimDurumu.Tamamlandi : BasvuruAdimDurumu.Simdiki, nameof(Duzenle)),
                new(2, "Belgeler ve dersler", Durum(2, ikinciTamam, girdi.Belgeler.Count > 0 || girdi.Dersler.Count > 0), Eylem(nameof(Belgeler))),
                new(3, "Muafiyet talebi", Durum(3, ucuncuTamam, girdi.TalepTuru is not null), Eylem(nameof(Talep))),
                new(4, "Kontrol ve gönder", Durum(4, false, false), Eylem(nameof(Gonder))),
            ],
            acikAdim);
    }

    // ---- 3. adım: muafiyet talebi ----

    [HttpGet]
    public async Task<IActionResult> Talep(int id)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));
        if (!BirinciAdimTamam(basvuru)) return RedirectToAction(nameof(Duzenle), new { id });

        return View(await TalepModeli(basvuru, basvuru.TalepTuru, basvuru.TalepGerekcesi, null));
    }

    [HttpPost]
    public async Task<IActionResult> Talep(int id, MuafiyetTalebiTuru? talepTuru, string? gerekce, int[]? secilen)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        if (talepTuru is not { } tur || !Enum.IsDefined(tur))
        {
            ModelState.AddModelError(nameof(talepTuru), "Talebinizi seçin.");
        }
        if (gerekce is { Length: > BasvuruKurallari.GerekceEnUzun })
        {
            ModelState.AddModelError(nameof(gerekce), $"Gerekçe en fazla {BasvuruKurallari.GerekceEnUzun} karakter olabilir.");
        }
        if (!ModelState.IsValid) return View(await TalepModeli(basvuru, talepTuru, gerekce, secilen));

        await basvurular.TalebiKaydetAsync(basvuru, talepTuru!.Value, gerekce, secilen ?? []);
        TempData["TalepKaydedildi"] = true;
        return RedirectToAction(nameof(Talep), new { id });
    }

    private async Task<TalepViewModel> TalepModeli(MuafiyetBasvurusu basvuru, MuafiyetTalebiTuru? tur, string? gerekce, int[]? secilen)
    {
        var liste = await dersler.ListeleAsync(basvuru.Id);
        return new TalepViewModel
        {
            Yan = await YanModeli(basvuru, acikAdim: 3),
            Dersler = liste.Select(d => new TalepDersi(d.Id, d.Kod, d.Ad, DersKurallari.Ad(d.HarfNotu), DersKurallari.BasarisizMi(d.HarfNotu),
                secilen is null ? d.MuafiyetIsteniyor : secilen.Contains(d.Id))).ToList(),
            TalepTuru = tur,
            Gerekce = gerekce,
        };
    }

    // ---- 4. adım: kontrol ve gönder ----

    [HttpGet]
    public async Task<IActionResult> Gonder(int id)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));
        if (!BirinciAdimTamam(basvuru)) return RedirectToAction(nameof(Duzenle), new { id });

        return View(await GonderModeli(basvuru, null));
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DilekcePdf(int id)
    {
        // Öğrencinin kendi başvurusu sorgu düzeyinde filtrelenir. Başka kimlikteki kayıt bulunamaz.
        var basvuru = await basvurular.OgrencininBasvurusuAsync(KullaniciId);
        if (basvuru is null || basvuru.Id != id ||
            !(await yetki.AuthorizeAsync(User, basvuru, KayitIslemleri.Goruntule)).Succeeded) return NotFound();

        Response.Headers.XContentTypeOptions = "nosniff";
        var ad = $"muafiyet-dilekcesi-{basvuru.BasvuruNo}.pdf";
        // Personelin öğrenci adına kaydettiği başvuruda özgün dilekçe zaten yüklenmiştir.
        if ((await belgeler.ListeleAsync(basvuru.Id)).FirstOrDefault(b => b.Tur == BelgeTuru.Dilekce) is { } dilekce)
        {
            var kayit = await belgeler.GetirAsync(basvuru.Id, dilekce.Id);
            if (kayit is null) return NotFound();
            var akis = await belgeler.IndirmekIcinAcAsync(kayit, DenetimAktoru.Oturum(User));
            return akis is null ? NotFound() : File(akis, "application/pdf", ad);
        }

        var profil = await profiller.GetirAsync(KullaniciId);
        var ogrenci = await kullanicilar.GetUserAsync(User);
        if (profil is null || ogrenci is null) return NotFound();

        var veri = DilekceVerisi.Olustur(basvuru, ogrenci, profil, await dersler.ListeleAsync(basvuru.Id));
        return File(MuafiyetDilekcesiPdf.Olustur(veri), "application/pdf", veri.Taslak ? $"taslak-{ad}" : ad);
    }

    [HttpPost]
    [ActionName(nameof(Gonder))]
    public async Task<IActionResult> GonderOnayla(int id, bool onay)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        if (!onay)
        {
            ModelState.AddModelError(nameof(onay), "Göndermek için bilgilerin doğruluğunu onaylayın.");
            return View(await GonderModeli(basvuru, null));
        }

        var eksikler = await basvurular.GonderAsync(basvuru);
        if (eksikler.Count > 0) return View(await GonderModeli(basvuru, eksikler));

        TempData["BasvuruGonderildi"] = true;
        return RedirectToAction(nameof(Index));
    }

    private async Task<GonderViewModel> GonderModeli(MuafiyetBasvurusu basvuru, IReadOnlyList<string>? eksikler)
    {
        var girdi = await basvurular.GonderimGirdisiAsync(basvuru);
        var profil = await profiller.GetirAsync(basvuru.OgrenciKullaniciId);
        var dersAdlari = (await dersler.ListeleAsync(basvuru.Id)).ToDictionary(d => d.Id, d => $"{d.Kod} {d.Ad}");
        var (yil, donemTuru) = BasvuruKurallari.DonemBelirle(DateOnly.FromDateTime(zaman.GetLocalNow().DateTime));
        return new GonderViewModel
        {
            Yan = await YanModeli(basvuru, acikAdim: 4),
            GeldigiUniversite = basvuru.GeldigiUniversite ?? "",
            GeldigiFakulteProgram = basvuru.GeldigiFakulteProgram ?? "",
            KayitSekli = profil is null ? "Profilde girilmemiş" : OgrenciProfiliKurallari.Ad(profil.GirisTuru),
            OgretimTuru = profil is null ? "Profilde girilmemiş" : OgrenciProfiliKurallari.Ad(profil.OgretimTuru),
            Talep = girdi.TalepTuru switch
            {
                MuafiyetTalebiTuru.TumUygunDersler => "Uygun olan tüm derslerden muaf olmak istiyorum.",
                MuafiyetTalebiTuru.SecilenDersler => "Yalnızca seçtiğim derslerden muafiyet istiyorum.",
                _ => "Seçilmedi",
            },
            Gerekce = girdi.TalepGerekcesi,
            TalepEdilenDersler = GonderimKontrolu.TalepEdilenDersler(girdi.TalepTuru, girdi.Dersler).Select(d => dersAdlari[d.Id]).ToList(),
            Belgeler = girdi.Belgeler.Select(b => $"{BelgeKurallari.Ad(b.Tur)}: {b.Ad}").ToList(),
            Donem = BasvuruKurallari.DonemAdi(yil, donemTuru),
            Eksikler = eksikler ?? GonderimKontrolu.Eksikler(girdi),
        };
    }

    private static bool BirinciAdimTamam(MuafiyetBasvurusu b) =>
        !string.IsNullOrEmpty(b.GeldigiUniversite) && !string.IsNullOrEmpty(b.GeldigiFakulteProgram);

    // ---- 2. adım: belgeler ----

    [HttpGet]
    public async Task<IActionResult> Belgeler(int id, int? oneri = null)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));
        if (!BirinciAdimTamam(basvuru)) return RedirectToAction(nameof(Duzenle), new { id });

        var model = await BelgelerModeli(basvuru);
        // Öneri yalnızca formu doldurur; kayıt öğrencinin “Dersi ekle” onayıyla oluşur.
        if (oneri is { } i && i >= 0 && i < model.Oneriler.Count) model = await BelgelerModeli(basvuru, Form(model.Oneriler[i]));
        return View(model);
    }

    private static DersFormu Form(TranskriptSatiri s) => new()
    {
        Kod = s.Kod,
        Ad = s.Ad,
        Kredi = s.Kredi is { } k ? DersKurallari.Yaz(k) : null,
        Akts = s.Akts is { } a ? DersKurallari.Yaz(a) : null,
        HarfNotu = s.HarfNotu,
    };

    /// <summary>Yüklenen transkriptlerden okunan ve henüz girilmemiş ders satırları.</summary>
    private async Task<IReadOnlyList<TranskriptSatiri>> TranskriptOnerileriAsync(int basvuruId,
        IReadOnlyList<Belge> belgeListesi, IEnumerable<string> girilenKodlar)
    {
        static string Sade(string kod) => kod.Replace(" ", "").Replace("-", "").ToUpperInvariant();
        var girilen = girilenKodlar.Select(Sade).ToHashSet();
        var oneriler = new List<TranskriptSatiri>();
        foreach (var belge in belgeListesi.Where(b => b.Tur == BelgeTuru.Transkript))
        {
            try
            {
                await using var akis = belgeler.Ac(belge);
                oneriler.AddRange(TranskriptOkuyucu.Oku(akis).Where(s => girilen.Add(Sade(s.Kod))));
            }
            catch (IOException)
            {
                // Depoda bulunamayan dosya için öneri üretilmez.
            }
        }
        return oneriler;
    }

    // İstek sınırı, 10 MB kuralının iki katıdır: biraz büyük dosya eyleme ulaşır ve öğrenci anlaşılır "en fazla 10 MB" iletisini
    // görür (asıl denetim BelgeKurallari ve yazılan bayt sayısıyla). Çok daha büyük istekler sunucuya ulaşmadan reddedilir.
    [HttpPost]
    [RequestSizeLimit(BelgeKurallari.YuklemeIstegiSiniri)]
    [RequestFormLimits(MultipartBodyLengthLimit = BelgeKurallari.YuklemeIstegiSiniri)]
    public async Task<IActionResult> BelgeYukle(int id, BelgeTuru tur, IFormFile? dosya, CancellationToken iptal)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        var hata = dosya is null
            ? "Yüklenecek dosyayı seçin."
            : await belgeler.YukleAsync(basvuru, tur, dosya.FileName, dosya.Length, dosya.OpenReadStream, iptal);
        TempData[hata is null ? "BelgeYuklendi" : "BelgeHatasi"] = hata ?? BelgeKurallari.GuvenliAd(dosya!.FileName);
        return RedirectToAction(nameof(Belgeler), new { id });
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Belge(int id, int belgeId)
    {
        var belge = await belgeler.GetirAsync(id, belgeId);
        if (belge is null) return NotFound();
        if (!(await yetki.AuthorizeAsync(User, belge.Basvuru, KayitIslemleri.Goruntule)).Succeeded) return NotFound();

        // İndirme olarak verilir ve türü tahmin ettirilmez; tarayıcı dosyayı bu uygulamanın sayfası gibi açmaz.
        Response.Headers.XContentTypeOptions = "nosniff";
        var akis = await belgeler.IndirmekIcinAcAsync(belge, DenetimAktoru.Oturum(User));
        return akis is null ? NotFound() : File(akis, "application/pdf", belge.OrijinalAd);
    }

    [HttpPost]
    public async Task<IActionResult> BelgeSil(int id, int belgeId)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        var belge = await belgeler.GetirAsync(id, belgeId);
        if (belge is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        await belgeler.SilAsync(belge);
        TempData["BelgeSilindi"] = belge.OrijinalAd;
        return RedirectToAction(nameof(Belgeler), new { id });
    }

    private async Task<BelgelerViewModel> BelgelerModeli(MuafiyetBasvurusu basvuru, DersFormu? dersFormu = null)
    {
        var liste = await belgeler.ListeleAsync(basvuru.Id);
        var adlar = liste.ToDictionary(b => b.Id, b => b.OrijinalAd);
        var dersListesi = await dersler.ListeleAsync(basvuru.Id);
        return new BelgelerViewModel
        {
            Yan = await YanModeli(basvuru, acikAdim: 2),
            Belgeler = liste.Select(b => new BelgeSatiri(
                b.Id, BelgeKurallari.Ad(b.Tur), b.OrijinalAd, b.Boyut, b.YuklenmeZamani,
                BelgeKurallari.KontrolMetni(b.KontrolDurumu, b.KontrolNotu), b.KontrolDurumu != BelgeKontrolDurumu.KontrolEdilmedi)).ToList(),
            YeniBelgeEklenebilir = liste.Count < BelgeKurallari.EnFazlaBelgeSayisi,
            Dersler = dersListesi.Select(d => new DersSatiri(
                d.Id, d.Kod, d.Ad, DersKurallari.Yaz(d.Kredi), d.Akts is { } a ? DersKurallari.Yaz(a) : null,
                DersKurallari.Ad(d.HarfNotu), DersKurallari.BasarisizMi(d.HarfNotu), d.YabanciDil,
                d.IcerikBelgeId is { } bid && adlar.TryGetValue(bid, out var ad) ? ad : null,
                d.HaftalikSaat?.ToString(CultureInfo.InvariantCulture))).ToList(),
            YeniDersEklenebilir = dersListesi.Count < DersKurallari.EnFazlaDersSayisi,
            IcerikBelgeleri = await IcerikSecenekleri(basvuru.Id),
            DersFormu = dersFormu ?? new DersFormu(),
            Oneriler = dersListesi.Count < DersKurallari.EnFazlaDersSayisi
                ? await TranskriptOnerileriAsync(basvuru.Id, liste, dersListesi.Select(d => d.Kod))
                : [],
        };
    }

    private async Task<IReadOnlyList<(int Id, string Ad)>> IcerikSecenekleri(int basvuruId) =>
        (await dersler.IcerikBelgeleriAsync(basvuruId)).Select(b => (b.Id, $"{b.OrijinalAd} ({BelgeKurallari.Ad(b.Tur)})")).ToList();

    // ---- 2. adım: transkript dersleri (öğrenci elle girer; Md. 7) ----

    [HttpPost]
    public async Task<IActionResult> DersEkle(int id, [Bind(Prefix = "DersFormu")] DersFormu form)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        var bilgi = DersBilgisiCoz(form, "DersFormu");
        if (bilgi is not null && await dersler.EkleAsync(basvuru, bilgi) is { } hata)
        {
            ModelState.AddModelError("DersFormu", hata);
            bilgi = null;
        }
        if (bilgi is null) return View(nameof(Belgeler), await BelgelerModeli(basvuru, form));

        TempData["DersEklendi"] = bilgi.Kod;
        return RedirectToAction(nameof(Belgeler), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> DersDuzenle(int id, int dersId)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        var ders = await dersler.GetirAsync(id, dersId);
        if (ders is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        return View(await DersDuzenleModeli(basvuru, dersId, new DersFormu
        {
            Kod = ders.Kod,
            Ad = ders.Ad,
            Kredi = DersKurallari.Yaz(ders.Kredi),
            Akts = ders.Akts is { } a ? DersKurallari.Yaz(a) : null,
            HaftalikSaat = ders.HaftalikSaat?.ToString(CultureInfo.InvariantCulture),
            HarfNotu = ders.HarfNotu,
            YabanciDil = ders.YabanciDil,
            IcerikBelgeId = ders.IcerikBelgeId,
        }));
    }

    [HttpPost]
    public async Task<IActionResult> DersDuzenle(int id, int dersId, [Bind(Prefix = "Form")] DersFormu form)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        var ders = await dersler.GetirAsync(id, dersId);
        if (ders is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        var bilgi = DersBilgisiCoz(form, "Form");
        if (bilgi is not null && await dersler.GuncelleAsync(basvuru, ders, bilgi) is { } hata)
        {
            ModelState.AddModelError("Form", hata);
            bilgi = null;
        }
        if (bilgi is null) return View(await DersDuzenleModeli(basvuru, dersId, form));

        TempData["DersGuncellendi"] = bilgi.Kod;
        return RedirectToAction(nameof(Belgeler), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> DersSil(int id, int dersId)
    {
        var basvuru = await DuzenlenecekBasvuruAsync(id);
        if (basvuru is null) return NotFound();
        var ders = await dersler.GetirAsync(id, dersId);
        if (ders is null) return NotFound();
        if (basvuru.Durum != BasvuruDurumu.Taslak) return RedirectToAction(nameof(Index));

        await dersler.SilAsync(basvuru, ders);
        TempData["DersSilindi"] = ders.Kod;
        return RedirectToAction(nameof(Belgeler), new { id });
    }

    private async Task<DersDuzenleViewModel> DersDuzenleModeli(MuafiyetBasvurusu basvuru, int dersId, DersFormu form) => new()
    {
        Yan = await YanModeli(basvuru, acikAdim: 2),
        DersId = dersId,
        IcerikBelgeleri = await IcerikSecenekleri(basvuru.Id),
        Form = form,
    };

    // Biçim kuralları; hata varsa ModelState'e ekler ve null döner. Kod ve ad kırpılır, yazıldığı gibi saklanır.
    private DersBilgisi? DersBilgisiCoz(DersFormu form, string onek)
    {
        var (kredi, krediHatasi) = DersKurallari.KrediAktsCoz(form.Kredi);
        if (krediHatasi is not null) ModelState.AddModelError($"{onek}.Kredi", krediHatasi);
        var (akts, aktsHatasi) = DersKurallari.KrediAktsCoz(form.Akts);
        if (aktsHatasi is not null) ModelState.AddModelError($"{onek}.Akts", aktsHatasi);
        var (saat, saatHatasi) = DersKurallari.HaftalikSaatCoz(form.HaftalikSaat);
        if (saatHatasi is not null) ModelState.AddModelError($"{onek}.HaftalikSaat", saatHatasi);
        // R8: AKTS de saat de yoksa (biçim hatası olmayan boş alanlarda) saat alanı zorunludur.
        if (aktsHatasi is null && saatHatasi is null && !DersKurallari.AktsVeyaSaatVar(akts, saat))
        {
            ModelState.AddModelError($"{onek}.HaftalikSaat", DersKurallari.SaatGerekliHatasi);
        }
        if (form.HarfNotu is { } not && !Enum.IsDefined(not)) ModelState.AddModelError($"{onek}.HarfNotu", "Harf notunu listeden seçin.");

        var kod = form.Kod?.Trim();
        var ad = form.Ad?.Trim();
        if (!ModelState.IsValid || string.IsNullOrEmpty(kod) || string.IsNullOrEmpty(ad) || kredi is null || form.HarfNotu is null)
        {
            return null;
        }
        return new DersBilgisi(kod, ad, kredi.Value, akts, form.HarfNotu.Value, form.YabanciDil, form.IcerikBelgeId, saat);
    }
}
