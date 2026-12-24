using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.YazOkulu;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class KuralAyarlariController : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.KuralAyarlari)]
    public IActionResult Index() => View(new KuralAyarlariGorunumu(
        IntibakKurallari.AktsToleransi, YazOkuluKuralAyarlari.Varsayilan));
}

public sealed record KuralAyarlariGorunumu(decimal AktsToleransi, YazOkuluKuralAyarlari YazOkulu);
