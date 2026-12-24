using Intibak.Web.Services;
using Intibak.Web.Services.Panel;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

// Bölüm panelinin girişi: dönem seçimi (Md. 6). Başvurular dönem seçilmeden listelenmez.
// Bölüm alanındaki her controller BolumPaneli politikasını ister; öğrenci ve sistem yöneticisi giremez.
[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
public class AnaSayfaController(IBasvuruPaneliVerisi veri, BasvuruSureTakibi sureTakibi) : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Index()
    {
        // Güncel dönem, bugünün tarihine göre (Md. 6: Ağustos–Ocak Güz, Şubat–Temmuz Bahar).
        var guncel = BasvuruKurallari.DonemBelirle(sureTakibi.Bugun);
        return View(BasvuruPaneliGorunumu.Donemler(await veri.DonemSayimlariAsync(), guncel,
            await veri.DonemSureKayitlariAsync(), sureTakibi));
    }
}
