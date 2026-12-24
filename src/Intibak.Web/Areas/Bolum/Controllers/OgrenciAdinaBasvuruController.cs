using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

[Area("Bolum")]
[Route("Bolum/OgrenciAdinaBasvuru")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OgrenciAdinaBasvuruController(OgrenciAdinaBasvuruServisi servis) : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.Komisyon)]
    public IActionResult Index() => FormuGoster(new()
    {
        Ogrenciler = [new() { Dersler = [new()] }],
    });

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    [RequestSizeLimit(OgrenciAdinaBasvuruServisi.IstekSiniri)]
    [RequestFormLimits(MultipartBodyLengthLimit = OgrenciAdinaBasvuruServisi.IstekSiniri, ValueCountLimit = 10000)]
    public async Task<IActionResult> Index(OgrenciAdinaBasvuruFormu form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await servis.OlusturAsync(form, DenetimAktoru.Oturum(User), ct);
            if (sonuc.DonemId is { } donem)
            {
                TempData["OgrenciAdinaBasvuruBildirimi"] = $"{sonuc.BasvuruIdleri.Count} başvuru oluşturuldu.";
                return RedirectToAction("Index", "Basvurular", new { donem, ara = form.Sayi?.Trim() });
            }
            foreach (var hata in sonuc.Hatalar) ModelState.AddModelError(string.Empty, hata);
        }

        foreach (var ogrenci in form.Ogrenciler)
            ogrenci.BelgelerDogrulandi = false;
        return FormuGoster(form);
    }

    private ViewResult FormuGoster(OgrenciAdinaBasvuruFormu form)
    {
        ViewData["Bugun"] = servis.Bugun;
        var (yil, tur) = BasvuruKurallari.DonemBelirle(servis.Bugun);
        ViewData["Donem"] = BasvuruKurallari.DonemAdi(yil, tur);
        return View("Index", form);
    }
}
