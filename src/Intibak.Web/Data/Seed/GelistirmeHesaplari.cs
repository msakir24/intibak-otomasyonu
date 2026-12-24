using Intibak.Web.Domain;
using Microsoft.AspNetCore.Identity;

namespace Intibak.Web.Data.Seed;

/// <summary>
/// YALNIZCA GELİŞTİRME: User Secrets'taki <c>GelistirmeHesaplari</c> listesinden test hesapları oluşturur. Parolalar
/// kodda veya depoda değil, User Secrets'tadır. Kullanıcı adı zaten varsa yalnızca parolası User Secrets'takiyle
/// eşitlenir (rol değiştirilmez, hiçbir hesap silinmez). Gerçek öğrenci ve personel hesapları bu yolla oluşturulmaz.
/// <code>
/// dotnet user-secrets set "GelistirmeHesaplari:0:KullaniciAdi" "999900001" --project src/Intibak.Web
/// dotnet user-secrets set "GelistirmeHesaplari:0:AdSoyad" "Geliştirme Öğrencisi" --project src/Intibak.Web
/// dotnet user-secrets set "GelistirmeHesaplari:0:Rol" "Ogrenci" --project src/Intibak.Web
/// dotnet user-secrets set "GelistirmeHesaplari:0:Sifre" "..." --project src/Intibak.Web
/// </code>
/// </summary>
public static class GelistirmeHesaplari
{
    private sealed class Hesap
    {
        public string? KullaniciAdi { get; set; }
        public string? AdSoyad { get; set; }
        public string? Rol { get; set; }
        public string? Sifre { get; set; }
    }

    public static async Task OlusturAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        var hesaplar = configuration.GetSection("GelistirmeHesaplari").Get<List<Hesap>>() ?? [];
        if (hesaplar.Count == 0) return;

        using var scope = services.CreateScope();
        var kullanicilar = scope.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();

        foreach (var hesap in hesaplar)
        {
            if (string.IsNullOrWhiteSpace(hesap.KullaniciAdi) || string.IsNullOrWhiteSpace(hesap.AdSoyad)
                || string.IsNullOrEmpty(hesap.Sifre) || !Roller.Tumu.Contains(hesap.Rol))
            {
                logger.LogWarning("Geliştirme hesabı eksik veya geçersiz tanımlanmış; atlandı.");
                continue;
            }
            if (await kullanicilar.FindByNameAsync(hesap.KullaniciAdi) is { } mevcut)
            {
                await ParolayiEsitleAsync(kullanicilar, mevcut, hesap.Sifre, logger);
                continue;
            }

            // Parola kuralları test hesabında uygulanmaz (bkz. ParolayiEsitleAsync); parola özet olarak saklanır.
            var kullanici = new Kullanici { UserName = hesap.KullaniciAdi, AdSoyad = hesap.AdSoyad };
            kullanici.PasswordHash = kullanicilar.PasswordHasher.HashPassword(kullanici, hesap.Sifre);
            var sonuc = await kullanicilar.CreateAsync(kullanici);
            if (sonuc.Succeeded) sonuc = await kullanicilar.AddToRoleAsync(kullanici, hesap.Rol!);

            if (sonuc.Succeeded)
            {
                logger.LogInformation("Geliştirme hesabı oluşturuldu: {KullaniciAdi} ({Rol}).", hesap.KullaniciAdi, hesap.Rol);
            }
            else
            {
                logger.LogWarning("Geliştirme hesabı oluşturulamadı: {KullaniciAdi}: {Hatalar}", hesap.KullaniciAdi,
                    string.Join(" ", sonuc.Errors.Select(e => e.Description)));
            }
        }
    }

    // User Secrets'taki parola değiştirildiyse test hesabının parolası da ona göre yenilenir ve kilidi açılır.
    private static async Task ParolayiEsitleAsync(UserManager<Kullanici> kullanicilar, Kullanici kullanici, string sifre, ILogger logger)
    {
        if (await kullanicilar.CheckPasswordAsync(kullanici, sifre)) return;

        // Test hesabında parola kuralları (uzunluk, harf türleri) bilerek uygulanmaz; parola yine Identity'nin
        // parola özetiyle saklanır. Gerçek hesaplar UserManager'ın kurallarından geçer.
        kullanici.PasswordHash = kullanicilar.PasswordHasher.HashPassword(kullanici, sifre);
        var sonuc = await kullanicilar.UpdateSecurityStampAsync(kullanici);
        if (sonuc.Succeeded)
        {
            await kullanicilar.ResetAccessFailedCountAsync(kullanici);
            await kullanicilar.SetLockoutEndDateAsync(kullanici, null);
            logger.LogInformation("Geliştirme hesabının parolası User Secrets'a göre güncellendi: {KullaniciAdi}.", kullanici.UserName);
        }
        else
        {
            logger.LogWarning("Geliştirme hesabının parolası güncellenemedi: {KullaniciAdi}: {Hatalar}", kullanici.UserName,
                string.Join(" ", sonuc.Errors.Select(e => e.Description)));
        }
    }
}
