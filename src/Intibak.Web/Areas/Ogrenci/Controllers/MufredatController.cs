using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Ogrenci.Controllers;

/// <summary>Bölümün müfredatı (yalnızca görüntüleme). Veri MufredatServisi'nden gelir; controller sorgu yazmaz.</summary>
[Area("Ogrenci")]
[Authorize(Policy = Politikalar.Ogrenci)]
public class MufredatController(MufredatServisi mufredat) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await mufredat.OgrenciIcinAsync());

    [HttpGet]
    public async Task<IActionResult> Ders(int id) =>
        await mufredat.DersAsync(id) is { } ders ? View(ders) : NotFound();
}
