using System.Security.Claims;
using Intibak.Web.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>Bir öğrenci kaydı üzerinde istenen işlem.</summary>
public static class KayitIslemleri
{
    public static OperationAuthorizationRequirement Goruntule { get; } = new() { Name = nameof(Goruntule) };

    /// <summary>Öğrencinin kendi kaydını değiştirmesi (taslak). Kaydın durumu ayrıca iş kuralında denetlenir.</summary>
    public static OperationAuthorizationRequirement OgrenciDuzenle { get; } = new() { Name = nameof(OgrenciDuzenle) };

    /// <summary>Komisyonun değerlendirmesi (eşleştirme, karar girme).</summary>
    public static OperationAuthorizationRequirement Degerlendir { get; } = new() { Name = nameof(Degerlendir) };
}

/// <summary>
/// Kayda dayalı yetki: rol tek başına yetmez, kaydın kime ait olduğu da denetlenir. Controller'da
/// <c>IAuthorizationService.AuthorizeAsync(User, kayit, KayitIslemleri.Goruntule)</c> ile çağrılır.
/// <list type="bullet">
/// <item>Öğrenci yalnızca kendi kaydını görür ve düzenler.</item>
/// <item>Komisyon üyesi ve başkanı gönderilmiş başvuruya ait kayıtları görür ve değerlendirir; taslağa erişemez, öğrencinin yerine düzenleyemez.</item>
/// <item>Bölüm başkanı gönderilmiş başvuruya ait kayıtları yalnızca görür.</item>
/// <item>Sistem yöneticisinin kayıt içeriğine erişimi yoktur.</item>
/// </list>
/// Listelerde de aynı kural sorgu düzeyinde uygulanmalıdır (öğrenci için <c>Where(k => k.OgrenciKullaniciId == id)</c>);
/// bu işleyici tek bir kaydı denetler.
/// </summary>
public sealed class KayitYetkiIsleyicisi : AuthorizationHandler<OperationAuthorizationRequirement, IOgrenciKaydi>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement, IOgrenciKaydi kayit)
    {
        var kullanici = context.User;
        var kullaniciId = kullanici.FindFirstValue(ClaimTypes.NameIdentifier);
        var kendiKaydi = kullaniciId is not null && kullanici.IsInRole(Roller.Ogrenci) && kullaniciId == kayit.OgrenciKullaniciId;
        // Personel yalnızca gönderilmiş başvuruya ait kayıtlara erişir; taslak yalnızca öğrencinindir.
        var personeleAcik = (kullanici.IsInRole(Roller.KomisyonUyesi) || kullanici.IsInRole(Roller.KomisyonBaskani)
                             || kullanici.IsInRole(Roller.BolumBaskani)) && kayit.GonderildiMi;
        var komisyon = personeleAcik && (kullanici.IsInRole(Roller.KomisyonUyesi) || kullanici.IsInRole(Roller.KomisyonBaskani));

        var izinli = requirement.Name switch
        {
            nameof(KayitIslemleri.Goruntule) => kendiKaydi || personeleAcik,
            nameof(KayitIslemleri.OgrenciDuzenle) => kendiKaydi,
            nameof(KayitIslemleri.Degerlendir) => komisyon,
            _ => false,
        };

        if (izinli) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
