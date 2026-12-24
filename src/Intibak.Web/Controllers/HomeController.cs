using System.Diagnostics;
using Intibak.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Controllers;

// Hata sayfaları başarısız isteğin yöntemiyle yeniden yürütülür. Belirteci geçersiz bir POST'un hata sayfası yeniden
// belirteç denetiminden geçerse sayfa hiç üretilemez; bu eylemler veri değiştirmediği için denetim yalnızca burada kapalıdır.
[AllowAnonymous]
[IgnoreAntiforgeryToken]
public class HomeController : Controller
{
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    /// <summary>
    /// Gövdesiz 4xx/5xx yanıtların sayfası. Metin nötrdür: kaydın olmadığını mı, erişilemediğini mi söylemez. Doğrudan
    /// açılırsa kendisi de "bulunamadı" döner. Yanıtın durum kodu yeniden yürütmede korunur.
    /// </summary>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Durum() =>
        HttpContext.Features.Get<IStatusCodeReExecuteFeature>() is null ? NotFound() : View(Response.StatusCode);
}
