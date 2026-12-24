using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

// Müfredat yönetimi: bölüm paneline giren her rol müfredatları görüntüler (BolumPaneli). Yazma işlemi (etkinleştirme)
// yalnızca Politikalar.MufredatYonetimi (bölüm başkanı) ile korunur ve [HttpPost]'tur; her eylemin politikası eylem
// düzeyinde açıkça yazılır (PanelErisimTestleri bunu denetler).
[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MufredatController(
    IMufredatYonetimiServisi servis,
    IMufredatEtkinlestirmeServisi etkinlestirme,
    IAuthorizationService yetki) : Controller
{
    private const string AktsAnahtari = "EtkinlestirmeAkts";

    [HttpGet]
    [Authorize(Policy = Politikalar.BolumPaneli)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await servis.ListeAsync(ct);
        model.IceAktarabilir = (await yetki.AuthorizeAsync(User, Politikalar.MufredatYonetimi)).Succeeded;
        return View(model);
    }

    [HttpGet]
    [Authorize(Policy = Politikalar.BolumPaneli)]
    public async Task<IActionResult> Ayrinti(int id, CancellationToken ct)
    {
        var model = await servis.AyrintiAsync(id, ct);
        if (model is null) return NotFound();

        // Etkinleştirme alanı yalnızca geçerli olmayan müfredatta ve bölüm başkanına görünür.
        if (!model.Gecerli && (await yetki.AuthorizeAsync(User, Politikalar.MufredatYonetimi)).Succeeded)
        {
            var onizleme = await etkinlestirme.OnizleAsync(id, null, ct);
            model.Etkinlestirme = new MufredatEtkinlestirmeGorunumu(
                onizleme.Eksikler,
                onizleme.Rapor is { Tutarli: false } rapor ? MufredatAktiflestirmeKurallari.TutarsizlikAyrintilari(rapor) : [],
                TempData[AktsAnahtari] as string);
        }
        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.MufredatYonetimi)]
    public async Task<IActionResult> Etkinlestir(int id, string? programAkts, CancellationToken ct)
    {
        // Metin kültürden bağımsız ayrıştırılır: tr-TR bağlayıcı "240.5" değerini 2405 okuyabilirdi.
        if (!MufredatAktiflestirmeKurallari.AktsAyristir(programAkts, out var akts))
        {
            TempData["Hata"] = "Program AKTS değeri sayı olarak girilmelidir (ör. 240 veya 240,5).";
            TempData[AktsAnahtari] = programAkts is { Length: <= 12 } ? programAkts.Trim() : null;
            return RedirectToAction(nameof(Ayrinti), new { id });
        }

        var sonuc = await etkinlestirme.EtkinlestirAsync(id, akts, DenetimAktoru.Oturum(User), ct);
        if (sonuc.Durum == MufredatEtkinlestirmeDurumu.Bulunamadi) return NotFound();

        if (sonuc.Basarili)
        {
            TempData["Bildirim"] = $"\"{sonuc.Ad}\" müfredatı geçerli olarak etkinleştirildi (program AKTS {MufredatYonetimiBicimi.Sayi(sonuc.ProgramAkts)})." +
                (sonuc.OncekiGecerliIdler.Count > 0 ? " Önceki geçerli müfredat geçerli değil durumuna alındı." : "");
        }
        else
        {
            TempData["Hata"] = sonuc.Durum switch
            {
                MufredatEtkinlestirmeDurumu.DenetimSirasindaSilindi =>
                    "Müfredat denetim sırasında silinmiş. Hiçbir değişiklik yapılmadı.",
                MufredatEtkinlestirmeDurumu.DenetimSirasindaDegisti =>
                    "Müfredat denetim sırasında değişti; hiçbir değişiklik yapılmadı. " + string.Join(' ', sonuc.Eksikler),
                _ => "Müfredat etkinleştirilemedi; hiçbir değişiklik yapılmadı. " + string.Join(' ', sonuc.Eksikler),
            };
            TempData[AktsAnahtari] = MufredatYonetimiBicimi.Sayi(akts);
        }
        return RedirectToAction(nameof(Ayrinti), new { id });
    }
}
