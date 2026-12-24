using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Ogrenci.Controllers;

// Menüdeki sayfalar henüz yapılmadı. Her biri ne zaman geleceğini açıkça söyleyen bir sayfa gösterir.

[Area("Ogrenci")]
[Authorize(Policy = Politikalar.Ogrenci)]
public class BelgelerimController(UserManager<Kullanici> kullanicilar, BasvuruServisi basvurular,
    BelgeServisi belgeler) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var kullaniciId = kullanicilar.GetUserId(User)
            ?? throw new InvalidOperationException("Oturumda kullanıcı kimliği yok.");
        var basvuru = await basvurular.OgrencininBasvurusuAsync(kullaniciId);
        var kayitlar = basvuru is null ? [] : await belgeler.ListeleAsync(basvuru.Id);
        return View(new BelgelerimViewModel(basvuru?.Id, basvuru?.BasvuruNo,
            basvuru?.Durum == BasvuruDurumu.Taslak,
            kayitlar.Select(b => new OgrenciBelgesiViewModel(b.Id, b.OrijinalAd,
                BelgeKurallari.Ad(b.Tur), BelgeKurallari.KontrolMetni(b.KontrolDurumu, b.KontrolNotu),
                TurkiyeZamani.Gun(b.YuklenmeZamani))).ToList()));
    }
}
