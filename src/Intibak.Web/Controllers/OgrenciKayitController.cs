using Intibak.Web.Services.Hesap;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;

namespace Intibak.Web.Controllers;

[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OgrenciKayitController(OgrenciKayitServisi kayit) : Controller
{
    [NonAction]
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        base.OnActionExecuting(context);
    }

    [HttpGet]
    public IActionResult Index() => View(new OgrenciKayitEpostaModeli { Kullanilabilir = kayit.Kullanilabilir });

    [HttpPost]
    [EnableRateLimiting(OgrenciKayitServisi.HizPolitikasi)]
    public async Task<IActionResult> Index(OgrenciKayitEpostaModeli model)
    {
        model.Kullanilabilir = kayit.Kullanilabilir;
        if (!model.Kullanilabilir || !ModelState.IsValid) return View(model);

        await kayit.BaglantiGonderAsync(model.Eposta);
        return View("Durum", new OgrenciKayitDurumModeli("E-postanızı kontrol edin",
            "Adresiniz kayıt için uygunsa doğrulama bağlantısı gönderilir. Gelen kutunuzu ve gereksiz posta klasörünü kontrol edin."));
    }

    [HttpGet]
    public async Task<IActionResult> Dogrula(string? kod)
    {
        if (!await kayit.BaglantiGecerliMiAsync(kod)) return GecersizBaglanti();
        return View(new OgrenciKayitParolaModeli { Kod = kod ?? "" });
    }

    [HttpPost]
    [EnableRateLimiting(OgrenciKayitServisi.HizPolitikasi)]
    public async Task<IActionResult> Dogrula(OgrenciKayitParolaModeli model)
    {
        if (!await kayit.BaglantiGecerliMiAsync(model.Kod)) return GecersizBaglanti();
        if (!ModelState.IsValid) return ParolaFormu(model.Kod, "Şifre alanlarını kontrol edip yeniden deneyin.");

        var sonuc = await kayit.TamamlaAsync(model.Kod, model.Sifre);
        if (sonuc.Basarili)
            return View("Durum", new OgrenciKayitDurumModeli("Hesabınız oluşturuldu",
                "Öğrenci numaranız ve belirlediğiniz şifreyle giriş yapabilirsiniz."));
        if (!await kayit.BaglantiGecerliMiAsync(model.Kod)) return GecersizBaglanti();
        return ParolaFormu(model.Kod, sonuc.Hatalar.ToArray());
    }

    private IActionResult ParolaFormu(string kod, params string[] hatalar)
    {
        ModelState.Clear();
        foreach (var hata in hatalar) ModelState.AddModelError(string.Empty, hata);
        return View("Dogrula", new OgrenciKayitParolaModeli { Kod = kod });
    }

    private IActionResult GecersizBaglanti() => View("Durum",
        new OgrenciKayitDurumModeli("Bağlantı kullanılamıyor",
            "Bağlantı geçersiz, süresi dolmuş veya kullanılmış olabilir. Gerekirse yeni bağlantı isteyin.", true));
}
