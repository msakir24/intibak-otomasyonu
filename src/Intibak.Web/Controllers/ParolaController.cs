using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Intibak.Web.Controllers;

/// <summary>Personelin kendi parolasını değiştirdiği sayfa (bölüm ve yönetim panellerinden açılır).</summary>
[Authorize(Policy = Politikalar.PersonelHesabi)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ParolaController(ParolaDegistirmeServisi servis) : Controller
{
    [HttpGet]
    public IActionResult Degistir() => View();

    [HttpPost]
    [EnableRateLimiting(ParolaDegistirmeServisi.HizPolitikasi)]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Degistir(ParolaDegistirmeFormu form)
    {
        if (await servis.DegistirAsync(User, form.MevcutParola, form.YeniParola, form.YeniParolaTekrar) is { } hata)
        {
            // Parolalar ekrana geri yazılmaz.
            ModelState.Clear();
            ModelState.AddModelError(string.Empty, hata);
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return View();
        }
        TempData["Bildirim"] = "Parolanız değiştirildi. Diğer oturumlarınız en geç 5 dakika içinde kapanır.";
        return RedirectToAction(nameof(Degistir));
    }
}
