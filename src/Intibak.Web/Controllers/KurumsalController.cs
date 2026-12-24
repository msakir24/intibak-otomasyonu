using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Controllers;

/// <summary>
/// Kurumsal bilgilendirme sayfaları. Giriş yapmadan okunabilmelidir (kişisel veri girilmeden önce aydınlatma),
/// bu yüzden varsayılan "oturum açmış olmalı" politikasından muaftır. İçerik statiktir; kişisel veri göstermez.
/// </summary>
[AllowAnonymous]
public sealed class KurumsalController : Controller
{
    /// <summary>
    /// KVKK aydınlatma metni. Şu an yalnızca <b>taslak iskelet</b>tir; hukuki metin kurum hukuk biriminden gelecek ve
    /// yerine konacaktır (AŞ8). Giriş ekranına bağlantı eklenmemiştir (giriş ekranı kullanıcıya aittir).
    /// </summary>
    [HttpGet]
    public IActionResult Aydinlatma() => View();
}
