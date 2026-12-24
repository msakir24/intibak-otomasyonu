using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>
/// <c>ilk-sistem-yoneticisi</c> yönetim komutu (Program.cs). Web sunucusu başlamaz; yalnızca sunucuda, veritabanına erişimi
/// olan yetkili kişi çalıştırabilir. Web uç noktası yoktur.
/// <code>
/// dotnet run --project src/Intibak.Web -- ilk-sistem-yoneticisi &lt;kullanıcı no&gt; "&lt;ad soyad&gt;"
/// </code>
/// Yalnızca sistemde hiç sistem yöneticisi yokken çalışır; varsa reddeder. Parola komut satırı argümanı değildir (kabuk
/// geçmişine düşmesin diye): <see cref="PersonelHesapKomutu.KonsoldanParolaOku"/> ile yankısız, yıldızla iki kez sorulur
/// (girdi yönlendirilmişse ilk iki satırdan okunur). Parola hiçbir çıktıya, günlüğe veya denetim kaydına yazılmaz.
/// Çıkış kodu: 0 başarılı, 1 işlem/doğrulama hatası veya yönetici zaten var, 2 kullanım hatası.
/// </summary>
public static class IlkSistemYoneticisiKomutu
{
    public const string Ad = "ilk-sistem-yoneticisi";

    private static readonly string Kullanim =
        $"Kullanım:{Environment.NewLine}" +
        $"  {Ad} <kullanıcı no> \"<ad soyad>\"{Environment.NewLine}" +
        "Parola komut satırında verilmez; komut iki kez, gizleyerek sorar. Yalnızca sistemde hiç sistem yöneticisi yokken çalışır.";

    /// <param name="argumanlar">Komut adından sonraki argümanlar.</param>
    /// <param name="parolaOku">İstem metnini gösterip parolayı görünmeden okur.</param>
    public static async Task<int> CalistirAsync(IServiceProvider services, IReadOnlyList<string> argumanlar,
        Func<string, string?> parolaOku, TextWriter? cikti = null)
    {
        cikti ??= Console.Out;

        // Argümanlar yankılanmaz: yanlışlıkla üçüncü argüman olarak parola yazıldıysa ekrana basılmasın.
        if (argumanlar is not [var kullaniciNo, var adSoyad])
        {
            await cikti.WriteLineAsync(Kullanim);
            return 2;
        }

        var girdiHatalari = IlkSistemYoneticisiKurallari.GirdiHatalari(kullaniciNo, adSoyad);
        if (girdiHatalari.Count > 0)
        {
            foreach (var hata in girdiHatalari) await cikti.WriteLineAsync(hata);
            return 1;
        }

        using var kapsam = services.CreateScope();
        var servis = ActivatorUtilities.CreateInstance<IlkSistemYoneticisiServisi>(kapsam.ServiceProvider);

        // Parola sorulmadan önce hızlı ret; bağlayıcı kontrol servisteki işlemdedir.
        if (await servis.YoneticiVarMiAsync())
        {
            await cikti.WriteLineAsync(IlkSistemYoneticisiKurallari.YoneticiVarIletisi);
            await cikti.WriteLineAsync("İşlem yapılmadı; veritabanında değişiklik yok.");
            return 1;
        }

        var parola = parolaOku("Parola: ");
        var tekrar = parolaOku("Parola (tekrar): ");
        if (string.IsNullOrEmpty(parola) || parola != tekrar)
        {
            await cikti.WriteLineAsync("Parolalar boş veya birbirinden farklı; hesap oluşturulmadı.");
            return 1;
        }

        var sonuc = await servis.OlusturAsync(kullaniciNo, adSoyad, parola);
        foreach (var ileti in sonuc.Iletiler) await cikti.WriteLineAsync(ileti);
        if (!sonuc.Basarili) await cikti.WriteLineAsync("İşlem yapılmadı; veritabanında değişiklik yok.");
        return sonuc.Basarili ? 0 : 1;
    }
}
