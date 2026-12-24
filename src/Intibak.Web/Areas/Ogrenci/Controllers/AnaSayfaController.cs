using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Intibak.Web.Domain;

namespace Intibak.Web.Areas.Ogrenci.Controllers;

[Area("Ogrenci")]
[Authorize(Policy = Politikalar.Ogrenci)]
public class AnaSayfaController(UserManager<Kullanici> kullanicilar, BasvuruServisi basvurular) : Controller
{
    public async Task<IActionResult> Index()
    {
        var kullaniciId = kullanicilar.GetUserId(User)
            ?? throw new InvalidOperationException("Oturumda kullanıcı kimliği yok.");
        var basvuru = await basvurular.OgrencininBasvurusuAsync(kullaniciId);
        var girdi = basvuru is { Durum: BasvuruDurumu.Taslak }
            ? await basvurular.GonderimGirdisiAsync(basvuru)
            : null;
        return View(OgrenciAnaSayfaVerisi.Olustur(basvuru, girdi));
    }
}
