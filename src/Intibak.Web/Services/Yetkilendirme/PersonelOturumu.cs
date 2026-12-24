using System.Security.Claims;
using Intibak.Web.Domain;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>Bölüm paneli headbar özeti; ad, numara ve rol oturumdaki kullanıcının taleplerinden gelir.</summary>
public static class PersonelOturumu
{
    public static string RolAdi(string? rol) => rol switch
    {
        Roller.KomisyonUyesi => "Komisyon üyesi",
        Roller.KomisyonBaskani => "Komisyon başkanı",
        Roller.BolumBaskani => "Bölüm başkanı",
        Roller.SistemYoneticisi => "Sistem yöneticisi",
        _ => string.Empty,
    };

    public static PersonelOzetViewModel Ozet(ClaimsPrincipal kullanici)
    {
        var no = kullanici.Identity?.Name ?? string.Empty;
        return new PersonelOzetViewModel(
            kullanici.FindFirstValue(KimlikTalepleri.AdSoyad) ?? no,
            no,
            RolAdi(kullanici.FindAll(ClaimTypes.Role).Select(t => t.Value).FirstOrDefault()));
    }
}
