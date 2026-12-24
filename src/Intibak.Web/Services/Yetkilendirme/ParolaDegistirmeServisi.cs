using System.Security.Claims;
using Intibak.Web.Domain;
using Microsoft.AspNetCore.Identity;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>
/// Oturum açmış personelin kendi parolasını değiştirmesi. Mevcut parola hatalı denemeleri girişteki gibi sayılır (hesap
/// kilidi); kapalı veya kilitli hesabın parolası değişmez. Değişiklik ile işlem kaydı aynı işlemdedir. Başarıda güvenlik
/// damgası yenilenir: bu oturum tazelenir, diğer oturumlar en geç damga kontrol aralığında düşer. Parolalar hiçbir iletiye,
/// işlem kaydına veya günlüğe yazılmaz.
/// </summary>
public sealed class ParolaDegistirmeServisi(UserManager<Kullanici> kullanicilar, SignInManager<Kullanici> girisYoneticisi,
    IHesapIslemi islem, IDenetimKaydi denetim, ILogger<ParolaDegistirmeServisi> gunluk)
{
    public const string HizPolitikasi = "ParolaDegistirme";
    private const string Degistirilemedi = "Parola şu anda değiştirilemiyor. Lütfen yeniden deneyin.";

    /// <summary>Girdi kuralı hatası (veritabanına bakmadan); sorun yoksa <c>null</c>.</summary>
    public static string? GirdiHatasi(string? mevcut, string? yeni, string? tekrar)
    {
        if (string.IsNullOrEmpty(mevcut) || string.IsNullOrEmpty(yeni) || string.IsNullOrEmpty(tekrar))
            return "Mevcut parolanızı, yeni parolayı ve tekrarını girin.";
        // Girişteki sınır (128) ile aynı: daha uzun parola zaten girişte kabul edilmez.
        if (mevcut.Length > PersonelHesapKurallari.ParolaEnUzun) return "Mevcut parola hatalı.";
        if (yeni.Length > PersonelHesapKurallari.ParolaEnUzun)
            return $"Yeni parola en fazla {PersonelHesapKurallari.ParolaEnUzun} karakter olabilir.";
        if (yeni != tekrar) return "Parolalar birbirinden farklı.";
        if (yeni == mevcut) return "Yeni parola mevcut paroladan farklı olmalı.";
        return PersonelHesapKurallari.ParolaHatasi(yeni);
    }

    /// <summary>Başarılıysa <c>null</c>, değilse kullanıcıya gösterilecek ileti.</summary>
    public async Task<string?> DegistirAsync(ClaimsPrincipal oturum, string? mevcut, string? yeni, string? tekrar)
    {
        if (GirdiHatasi(mevcut, yeni, tekrar) is { } girdiHatasi) return girdiHatasi;
        if (await kullanicilar.GetUserAsync(oturum) is not { } kullanici) return Degistirilemedi;

        var denetleme = await girisYoneticisi.CheckPasswordSignInAsync(kullanici, mevcut!, lockoutOnFailure: true);
        if (denetleme.IsLockedOut)
        {
            return PersonelHesapKurallari.KapaliMi(kullanici.LockoutEnd)
                ? Degistirilemedi
                : "Çok sayıda hatalı deneme yapıldı. Lütfen 15 dakika sonra yeniden deneyin.";
        }
        if (!denetleme.Succeeded) return "Mevcut parola hatalı.";

        var basarili = await islem.CalistirAsync(async () =>
        {
            if (!(await kullanicilar.ChangePasswordAsync(kullanici, mevcut!, yeni!)).Succeeded) return false;
            await denetim.YazAsync(IslemTuru.ParolaYenilendi, DenetimAktoru.Oturum(oturum), new { yontem = "oturum" });
            return true;
        });
        if (!basarili) return Degistirilemedi;

        await girisYoneticisi.RefreshSignInAsync(kullanici);
        gunluk.LogInformation("Personel parolasını değiştirdi: {KullaniciAdi}.", kullanici.UserName);
        return null;
    }
}
