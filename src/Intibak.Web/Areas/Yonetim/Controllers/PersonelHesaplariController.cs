using System.Security.Claims;
using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Yonetim.Controllers;

/// <summary>
/// Sistem yöneticisinin personel hesap ekranı: liste, yeni personel hesabı, rol değiştirme, hesap kapatma/açma. Kurallar
/// <see cref="PersonelHesapServisi"/>'ndedir (<c>personel-hesap</c> komutuyla aynı servis): yalnızca komisyon üyesi,
/// komisyon başkanı ve bölüm başkanı rolleri atanabilir; öğrenci ve sistem yöneticisi hesaplarına dokunulmaz; sistem
/// yöneticisi kendi hesabını değiştiremez. Her değişiklik işlem kaydına oturumdaki yöneticiyle yazılır. İlk parola ekrana,
/// iletilere, denetim kaydına veya günlüğe yazılmaz. Kapatılan hesap süresiz kilitlenir ve açık oturumları düşer; açma kilidi kaldırır.
/// </summary>
[Area("Yonetim")]
[Authorize(Policy = Politikalar.SistemYonetimi)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonelHesaplariController(PersonelHesapServisi servis, TimeProvider zaman) : Controller
{
    private const string BildirimAnahtari = "Bildirim";
    private const string HataAnahtari = "Hata";

    [HttpGet]
    [Authorize(Policy = Politikalar.SistemYonetimi)]
    public async Task<IActionResult> Index() => View(await EkranAsync(new YeniPersonelHesabiFormu()));

    [HttpPost]
    [Authorize(Policy = Politikalar.SistemYonetimi)]
    [RequestSizeLimit(16384)]
    [RequestFormLimits(ValueCountLimit = 16, ValueLengthLimit = 2048)]
    public async Task<IActionResult> Olustur(YeniPersonelHesabiFormu form)
    {
        form.KullaniciAdi = form.KullaniciAdi?.Trim();
        form.AdSoyad = form.AdSoyad?.Trim();

        IReadOnlyList<string> hatalar = form.Hatalar();
        if (hatalar.Count == 0)
        {
            var sonuc = await servis.EkleAsync(form.KullaniciAdi!, form.AdSoyad!, form.Rol!, form.Parola!, DenetimAktoru.Oturum(User));
            if (sonuc.Basarili)
            {
                TempData[BildirimAnahtari] = string.Join(" ", sonuc.Iletiler);
                return RedirectToAction(nameof(Index));
            }
            hatalar = sonuc.Iletiler;
        }

        // Parola hiçbir koşulda geri yazılmaz; hatalar birlikte gösterilir.
        form.ParolayiTemizle();
        ModelState.Clear();
        foreach (var hata in hatalar) ModelState.AddModelError(string.Empty, hata);
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return View(nameof(Index), await EkranAsync(form));
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.SistemYonetimi)]
    [RequestSizeLimit(4096)]
    [RequestFormLimits(ValueCountLimit = 8, ValueLengthLimit = 1024)]
    public async Task<IActionResult> RolDegistir(RolDegistirFormu form)
    {
        var kullaniciAdi = form.KullaniciAdi?.Trim();
        if (string.IsNullOrEmpty(kullaniciAdi) || string.IsNullOrEmpty(form.Rol))
        {
            TempData[HataAnahtari] = "Hesap ve yeni rol seçilmelidir.";
            return RedirectToAction(nameof(Index));
        }

        var sonuc = await servis.RolDegistirAsync(kullaniciAdi, form.Rol, DenetimAktoru.Oturum(User));
        TempData[sonuc.Basarili ? BildirimAnahtari : HataAnahtari] = string.Join(" ", sonuc.Iletiler);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.SistemYonetimi)]
    [RequestSizeLimit(4096)]
    [RequestFormLimits(ValueCountLimit = 8, ValueLengthLimit = 1024)]
    public Task<IActionResult> Kapat(HesapDurumuFormu form) => DurumuDegistirAsync(form, kapatma: true);

    [HttpPost]
    [Authorize(Policy = Politikalar.SistemYonetimi)]
    [RequestSizeLimit(4096)]
    [RequestFormLimits(ValueCountLimit = 8, ValueLengthLimit = 1024)]
    public Task<IActionResult> Ac(HesapDurumuFormu form) => DurumuDegistirAsync(form, kapatma: false);

    private async Task<IActionResult> DurumuDegistirAsync(HesapDurumuFormu form, bool kapatma)
    {
        var kullaniciAdi = form.KullaniciAdi?.Trim();
        if (string.IsNullOrEmpty(kullaniciAdi))
        {
            TempData[HataAnahtari] = "Hesap seçilmelidir.";
            return RedirectToAction(nameof(Index));
        }

        var sonuc = kapatma
            ? await servis.KapatAsync(kullaniciAdi, DenetimAktoru.Oturum(User))
            : await servis.AcAsync(kullaniciAdi, DenetimAktoru.Oturum(User));
        TempData[sonuc.Basarili ? BildirimAnahtari : HataAnahtari] = string.Join(" ", sonuc.Iletiler);
        return RedirectToAction(nameof(Index));
    }

    private async Task<PersonelHesapEkraniModeli> EkranAsync(YeniPersonelHesabiFormu form) =>
        PersonelHesapEkraniModeli.Olustur(await servis.ListeleAsync(zaman.GetUtcNow()), User.FindFirstValue(ClaimTypes.NameIdentifier), form);
}
