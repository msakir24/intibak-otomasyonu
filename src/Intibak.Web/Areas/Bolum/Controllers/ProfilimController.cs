using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

/// <summary>Panel personelinin hesap bilgileri (salt okunur); parola değiştirme buradan açılır.</summary>
[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfilimController : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.BolumPaneli)]
    public IActionResult Index() => View(PersonelOturumu.Ozet(User));
}
