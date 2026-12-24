using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Yonetim.Controllers;

/// <summary>Yönetim alanının giriş adresi (<c>/Yonetim</c>); sistem yöneticisini personel hesap ekranına götürür.</summary>
[Area("Yonetim")]
[Authorize(Policy = Politikalar.SistemYonetimi)]
public sealed class AnaSayfaController : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.SistemYonetimi)]
    public IActionResult Index() => RedirectToAction("Index", "PersonelHesaplari", new { area = "Yonetim" });
}
