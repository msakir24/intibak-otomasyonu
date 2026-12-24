using System.Security.Claims;
using Intibak.Web.Domain;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Intibak.Web.Services.Yetkilendirme;

public static class KimlikTalepleri
{
    /// <summary>Oturumdaki kullanıcının ad soyadı (<see cref="Kullanici.AdSoyad"/>).</summary>
    public const string AdSoyad = "intibak:ad_soyad";
}

/// <summary>
/// Oturum açılırken kullanıcının ad soyadını oturum çerezine ekler. Öğrenci numarası Identity'nin kullanıcı adı talebidir
/// (<see cref="ClaimTypes.Name"/>). Böylece headbar her istekte veritabanına gitmeden giriş yapan kişinin kendi kaydını gösterir.
/// Talepler oturum yenilendiğinde (güvenlik damgası doğrulaması) veritabanından yeniden üretilir.
/// </summary>
public sealed class KullaniciTalepFabrikasi(
    UserManager<Kullanici> kullanicilar,
    RoleManager<IdentityRole> roller,
    IOptions<IdentityOptions> secenekler)
    : UserClaimsPrincipalFactory<Kullanici, IdentityRole>(kullanicilar, roller, secenekler)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Kullanici kullanici)
    {
        var kimlik = await base.GenerateClaimsAsync(kullanici);
        kimlik.AddClaim(new Claim(KimlikTalepleri.AdSoyad, kullanici.AdSoyad));
        return kimlik;
    }
}

public static class OturumOgrencisi
{
    /// <summary>
    /// Headbar özeti: ad soyad ve öğrenci numarası oturumdaki kullanıcıdan gelir. GANO burada yoktur; öğrenci bilgi
    /// sisteminden ayrıca istenir (bkz. <see cref="Obis.IOgrenciBilgiKaynagi"/>).
    /// </summary>
    public static OgrenciOzetViewModel Ozet(ClaimsPrincipal kullanici)
    {
        var ogrenciNo = kullanici.Identity?.Name ?? string.Empty;
        // Bu talep eklenmeden önce açılmış oturumlarda yoktur; o durumda numara gösterilir.
        var adSoyad = kullanici.FindFirstValue(KimlikTalepleri.AdSoyad) ?? ogrenciNo;
        return new OgrenciOzetViewModel(adSoyad, ogrenciNo);
    }
}
