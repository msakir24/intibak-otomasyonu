using Intibak.Web.Services;
using Intibak.Web.Services.Hesap;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Controllers;

public sealed class DemoController(IWebHostEnvironment ortam) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Posta()
    {
        if (!ortam.IsEnvironment(DemoOrtam.Ad) || !DemoOrtam.IstekYerelMi(HttpContext)) return NotFound();
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var kutu = HttpContext.RequestServices.GetRequiredService<DemoPostaKutusu>();
        return View(kutu.Liste());
    }
}
