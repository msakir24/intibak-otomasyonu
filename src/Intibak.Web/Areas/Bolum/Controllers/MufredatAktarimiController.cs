using Intibak.Web.Services;
using Intibak.Web.Services.MufredatAktarimi;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

/// <summary>
/// Müfredat .xlsx dosyasının içe aktarılması (Yönerge Md. 27, 32): boş şablon, yükleme ve doğrulama raporu, açık onayla
/// kayıt. Bütün eylemler ayrıca MufredatYonetimi (bölüm başkanı) ister. Onizle veritabanına yazmaz; yazan tek eylem Kaydet'tir.
/// </summary>
[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MufredatAktarimiController(MufredatIceAktarmaServisi servis) : Controller
{
    // Sınırı biraz aşan dosya eyleme ulaşsın ve anlaşılır ileti gösterilsin; daha büyük istek okunmadan reddedilir.
    private const long YuklemeIstegiSiniri = 2 * ExcelOkuyucu.EnBuyukBoyut;

    [HttpGet]
    [Authorize(Policy = Politikalar.MufredatYonetimi)]
    public IActionResult Index() => View(new MufredatAktarimiViewModel());

    [HttpGet]
    [Authorize(Policy = Politikalar.MufredatYonetimi)]
    public async Task<IActionResult> Sablon(CancellationToken ct) =>
        File(await servis.SablonAsync(ct), ExcelOkuyucu.IcerikTuru, MufredatSablonuExcel.DosyaAdi);

    [HttpPost]
    [Authorize(Policy = Politikalar.MufredatYonetimi)]
    [RequestSizeLimit(YuklemeIstegiSiniri)]
    [RequestFormLimits(MultipartBodyLengthLimit = YuklemeIstegiSiniri)]
    public async Task<IActionResult> Onizle(IFormFile? dosya, CancellationToken ct)
    {
        if (dosya is null) return Sayfa("Yüklenecek Excel dosyasını seçin.");
        if (ExcelOkuyucu.YuklemeHatasi(dosya.FileName, dosya.Length) is { } hata) return Sayfa(hata);

        using var bellek = new MemoryStream();
        await dosya.CopyToAsync(bellek, ct);
        var sonuc = await servis.OnizleAsync(KullaniciId, dosya.FileName, bellek.ToArray(), ct);
        return Sayfa(sonuc.Hata, sonuc.Bildirimler, sonuc.Onizleme);
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.MufredatYonetimi)]
    public async Task<IActionResult> Kaydet(string? belirtec, bool onay, CancellationToken ct)
    {
        if (!onay && servis.OnizlemeBul(KullaniciId, belirtec) is { } bekleyen)
            return Sayfa("Kaydetmek için onay kutusunu işaretleyin.", bekleyen.Uyarilar, bekleyen);

        var sonuc = await servis.KaydetAsync(KullaniciId, belirtec, DenetimAktoru.Oturum(User), ct);
        if (!sonuc.Basarili) return Sayfa(sonuc.Hata, sonuc.Bildirimler);

        TempData["Bildirim"] = $"\"{sonuc.Ad}\" müfredatı içe aktarıldı. Geçerli değil durumundadır; mevcut müfredat ve başvurular değişmedi.";
        return RedirectToAction(nameof(MufredatController.Ayrinti), "Mufredat", new { id = sonuc.MufredatId });
    }

    private string KullaniciId => DenetimAktoru.Oturum(User).Id ?? throw new InvalidOperationException("Oturumda kullanıcı kimliği yok.");

    private ViewResult Sayfa(string? hata, IReadOnlyList<AktarimBildirimi>? bildirimler = null, MufredatOnizlemesi? onizleme = null) =>
        View(nameof(Index), MufredatAktarimiViewModel.Olustur(hata, bildirimler ?? [], onizleme));
}
