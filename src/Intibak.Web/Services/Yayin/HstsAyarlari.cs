using System.Globalization;
using Microsoft.AspNetCore.HttpsPolicy;

namespace Intibak.Web.Services.Yayin;

/// <summary>
/// HSTS süresi (AŞ8). Varsayılan çerçevenin 30 günüdür; kurum önerilen kademeye (1 hafta, 1 ay, 1 yıl) göre
/// <c>Hsts:MaxAgeGun</c> ile yükseltir. <c>includeSubDomains</c> ve <c>preload</c> bilerek eklenmedi: tüm alt alan adlarının
/// HTTPS olduğu doğrulanmadan açılmamalı (tarayıcı kararı önbelleğe alır, geri alması zordur) ve karar kuruma aittir.
/// Ara katman yalnızca geliştirme dışında ve yerel olmayan ana bilgisayarlarda başlık yazar.
/// </summary>
public static class HstsAyarlari
{
    public const string SureAnahtari = "Hsts:MaxAgeGun";
    public const int VarsayilanGun = 30;
    public const int EnFazlaGun = 730;

    public static void Uygula(HstsOptions secenekler, IConfiguration yapilandirma)
    {
        var metin = yapilandirma[SureAnahtari];
        var gun = VarsayilanGun;
        if (!string.IsNullOrWhiteSpace(metin) &&
            (!int.TryParse(metin, NumberStyles.None, CultureInfo.InvariantCulture, out gun) || gun < 1 || gun > EnFazlaGun))
        {
            throw new InvalidOperationException($"{SureAnahtari} 1 ile {EnFazlaGun} arasında bir gün sayısı olmalı.");
        }

        secenekler.MaxAge = TimeSpan.FromDays(gun);
    }
}
