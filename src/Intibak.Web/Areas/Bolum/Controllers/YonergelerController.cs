using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class YonergelerController : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public IActionResult Index() => View();
}
