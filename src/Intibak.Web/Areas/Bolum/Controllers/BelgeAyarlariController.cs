using Intibak.Web.Data;
using Intibak.Web.Services;
using Intibak.Web.Services.Ciktilar;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BelgeAyarlariController(IntibakDbContext db, BelgeAyarlariServisi servis,
    IAuthorizationService yetki) : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var kayit = await BelgeAyarlariServisi.KaydiOkuAsync(db, ct);
        var icerik = BelgeAyarlariServisi.IcerigiOku(kayit);
        var form = BelgeAyarlariForm.Olustur(icerik, kayit is null ? null : Convert.ToHexString(kayit.Surum));
        var duzenleyebilir = (await yetki.AuthorizeAsync(User, Politikalar.BelgeAyarlari)).Succeeded;
        if (duzenleyebilir && form.Uyeler.Count == 0) form.Uyeler.Add(new() { Baskan = true });
        return View(new BelgeAyarlariModeli(form, Ornek(icerik), duzenleyebilir));
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.BelgeAyarlari)]
    [RequestSizeLimit(65536)]
    [RequestFormLimits(ValueCountLimit = 128, ValueLengthLimit = 32768, MultipartBodyLengthLimit = 65536)]
    public async Task<IActionResult> Kaydet(BelgeAyarlariForm form, CancellationToken ct)
    {
        var (icerik, hatalar) = form.Dogrula(uyeZorunlu: true);
        HatalariEkle(hatalar);
        if (ModelState.IsValid)
        {
            if (await servis.KaydetAsync(icerik, form.Surum, DenetimAktoru.Oturum(User), ct))
            {
                TempData["Bildirim"] = "Belge ayarları kaydedildi.";
                return RedirectToAction(nameof(Index));
            }
            Response.StatusCode = StatusCodes.Status409Conflict;
            ModelState.AddModelError("", "Belge ayarları oturumunuz sırasında değişti. Güncel ayarları açıp değişikliklerinizi yeniden girin.");
            return View(nameof(Index), new BelgeAyarlariModeli(form, Ornek(icerik), true));
        }

        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        var kayit = await BelgeAyarlariServisi.KaydiOkuAsync(db, ct);
        return View(nameof(Index), new BelgeAyarlariModeli(form, Ornek(BelgeAyarlariServisi.IcerigiOku(kayit)), true));
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.BelgeAyarlari)]
    [RequestSizeLimit(65536)]
    [RequestFormLimits(ValueCountLimit = 128, ValueLengthLimit = 32768, MultipartBodyLengthLimit = 65536)]
    public IActionResult Onizle(BelgeAyarlariForm form)
    {
        var (icerik, hatalar) = form.Dogrula(uyeZorunlu: false);
        HatalariEkle(hatalar);
        if (!ModelState.IsValid) return UnprocessableEntity(new { hatalar = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage) });
        return Json(Ornek(icerik));
    }

    private void HatalariEkle(IReadOnlyList<string> hatalar)
    {
        foreach (var hata in hatalar) ModelState.AddModelError("", hata);
    }

    private static BelgeSablonu Ornek(BelgeAyarlariIcerigi icerik) => UstYaziPdf.MetniOlustur(icerik,
        [new("ÖRNEK-001", new DateOnly(2026, 9, 1))], "2026–2027 Güz", new DateOnly(2026, 9, 10),
        new DateOnly(2026, 9, 9), new TimeOnly(14, 30), "Yatay geçiş", 2);
}
