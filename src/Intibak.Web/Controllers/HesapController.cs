using System.Security.Claims;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Hesap;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Intibak.Web.Controllers;

[AllowAnonymous]
public class HesapController(SignInManager<Kullanici> girisYoneticisi, UserManager<Kullanici> kullanicilar,
    IDenetimKaydi denetim, SifreYenilemeServisi sifreYenileme) : Controller
{
    public const string GirisHizPolitikasi = "HesapGirisi";
    private const string GenelHata = "Numara veya şifre hatalı.";

    [HttpGet]
    public IActionResult Giris(string? returnUrl)
    {
        var alan = GirisYonlendirmesi.Alan(User.FindAll(ClaimTypes.Role).Select(t => t.Value));
        if (alan != KullaniciAlani.Yok)
        {
            return GuvenliYonlendir(alan, returnUrl);
        }
        ViewData["ReturnUrl"] = returnUrl;
        return View(new GirisViewModel());
    }

    [HttpPost]
    [EnableRateLimiting(GirisHizPolitikasi)]
    public async Task<IActionResult> Giris(GirisViewModel model, string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            model.Sifre = string.Empty;
            return View(model);
        }

        // Başarısız denemeler sayılır; 5 hatalı denemede hesap 15 dakika kilitlenir (Program.cs).
        var sonuc = await girisYoneticisi.PasswordSignInAsync(model.KullaniciNo, model.Sifre, isPersistent: false, lockoutOnFailure: true);
        model.Sifre = string.Empty;

        // Başarısız denemelerde istemcinin yazdığı numarayı veya parolayı denetim tablosuna kopyalama.
        if (!sonuc.Succeeded)
        {
            await denetim.YazAsync(IslemTuru.GirisBasarisiz, new DenetimAktoru(null, "", "Anonim"),
                new { kilitli = sonuc.IsLockedOut });
        }
        if (sonuc.IsLockedOut)
        {
            // Yönetici tarafından süresiz kapatılmış hesapta ne "15 dakika sonra" denir ne de hesabın kapalı olduğu söylenir:
            // yanlış parolayla aynı genel ileti gösterilir. Kilitli hesapta parola hiç denetlenmediğinden doğru parola da girişi açmaz.
            var kilitliHesap = await kullanicilar.FindByNameAsync(model.KullaniciNo);
            ModelState.AddModelError(string.Empty, kilitliHesap is not null && PersonelHesapKurallari.KapaliMi(kilitliHesap.LockoutEnd)
                ? GenelHata
                : "Çok sayıda hatalı deneme yapıldı. Lütfen 15 dakika sonra yeniden deneyin.");
            return View(model);
        }
        if (!sonuc.Succeeded)
        {
            // Kullanıcının var olup olmadığı açığa çıkmasın diye her durumda aynı ileti gösterilir.
            ModelState.AddModelError(string.Empty, GenelHata);
            return View(model);
        }

        // Gidilecek alan sunucudaki rollerden belirlenir. Açılacak ekranı olmayan hesapta (rolsüz veya rolleri çelişen
        // hesap) oturum kapatılır; sistem yöneticisi yönetim alanına gider.
        var kullanici = await kullanicilar.FindByNameAsync(model.KullaniciNo);
        var roller = kullanici is null ? [] : await kullanicilar.GetRolesAsync(kullanici);
        var alan = GirisYonlendirmesi.Alan(roller);
        var aktor = new DenetimAktoru(kullanici?.Id, kullanici?.UserName ?? "", string.Join(",", roller));
        if (alan == KullaniciAlani.Yok)
        {
            await girisYoneticisi.SignOutAsync();
            await denetim.YazAsync(IslemTuru.GirisBasarisiz, aktor, new { neden = "Alana erişim yok" });
            ModelState.AddModelError(string.Empty, "Bu hesapla şu anda giriş yapılamaz.");
            return View(model);
        }

        try
        {
            await denetim.YazAsync(IslemTuru.GirisBasarili, aktor, new { alan = alan.ToString() });
        }
        catch
        {
            await girisYoneticisi.SignOutAsync();
            throw;
        }
        return GuvenliYonlendir(alan, returnUrl);
    }

    [HttpPost]
    public async Task<IActionResult> Cikis()
    {
        await girisYoneticisi.SignOutAsync();
        if (User.Identity?.IsAuthenticated == true)
            await denetim.YazAsync(IslemTuru.Cikis, DenetimAktoru.Oturum(User), new { });
        return RedirectToAction(nameof(Giris));
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult SifremiUnuttum()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return View(new SifreYenilemeIstekModeli { Kullanilabilir = sifreYenileme.Kullanilabilir });
    }

    [HttpPost]
    [EnableRateLimiting(SifreYenilemeServisi.HizPolitikasi)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> SifremiUnuttum(SifreYenilemeIstekModeli model)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        model.Kullanilabilir = sifreYenileme.Kullanilabilir;
        if (!model.Kullanilabilir || !ModelState.IsValid) return View(model);
        await sifreYenileme.BaglantiGonderAsync(model.Eposta);
        return View("SifreYenilemeDurumu", new SifreYenilemeDurumModeli("E-postanızı kontrol edin",
            "Adresiniz doğrulanmış bir hesaba bağlıysa şifre yenileme bağlantısı gönderilir. Gelen kutunuzu ve gereksiz posta klasörünü kontrol edin."));
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> SifreYenile(string? id, string? kod)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await sifreYenileme.BaglantiGecerliMiAsync(id, kod)) return GecersizSifreBaglantisi();
        return View(new SifreYenilemeFormModeli { Id = id ?? "", Kod = kod ?? "" });
    }

    [HttpPost]
    [EnableRateLimiting(SifreYenilemeServisi.HizPolitikasi)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> SifreYenile(SifreYenilemeFormModeli model)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await sifreYenileme.BaglantiGecerliMiAsync(model.Id, model.Kod)) return GecersizSifreBaglantisi();
        if (!ModelState.IsValid) return SifreFormu(model, ["Şifre alanlarını kontrol edip yeniden deneyin."]);

        var sonuc = await sifreYenileme.TamamlaAsync(model.Id, model.Kod, model.Sifre);
        if (sonuc.Basarili)
            return View("SifreYenilemeDurumu", new SifreYenilemeDurumModeli("Şifreniz yenilendi", "Yeni şifrenizle giriş yapabilirsiniz."));
        if (!await sifreYenileme.BaglantiGecerliMiAsync(model.Id, model.Kod)) return GecersizSifreBaglantisi();
        return SifreFormu(model, sonuc.Hatalar);
    }

    private IActionResult SifreFormu(SifreYenilemeFormModeli model, IReadOnlyList<string> hatalar)
    {
        ModelState.Clear();
        foreach (var hata in hatalar) ModelState.AddModelError(string.Empty, hata);
        return View("SifreYenile", new SifreYenilemeFormModeli { Id = model.Id, Kod = model.Kod });
    }

    private IActionResult GecersizSifreBaglantisi() => View("SifreYenilemeDurumu",
        new SifreYenilemeDurumModeli("Bağlantı kullanılamıyor",
            "Bağlantı geçersiz, süresi dolmuş veya kullanılmış olabilir. Yeni bağlantı isteyin.", true));

    [HttpGet]
    public IActionResult ErisimEngellendi()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    // Yalnızca uygulama içi ve kullanıcının kendi alanındaki adreslere dönülür (açık yönlendirme saldırısını önler);
    // aksi hâlde kullanıcı kendi alanının ana sayfasına gider.
    private IActionResult GuvenliYonlendir(KullaniciAlani alan, string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) && GirisYonlendirmesi.AlanaAitMi(returnUrl, alan)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "AnaSayfa", new
            {
                area = alan switch
                {
                    KullaniciAlani.Bolum => "Bolum",
                    KullaniciAlani.Yonetim => "Yonetim",
                    _ => "Ogrenci",
                },
            });
}
