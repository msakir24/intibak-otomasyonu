using System.Text;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>
/// <c>personel-hesap</c> yönetim komutu (Program.cs). Web sunucusu başlamaz; yalnızca sunucuda, veritabanına erişimi olan
/// yetkili kişi çalıştırabilir. Herkese açık kayıt veya rol atayan web uç noktası yoktur.
/// <code>
/// dotnet run --project src/Intibak.Web -- personel-hesap ekle &lt;personel no&gt; "&lt;ad soyad&gt;" &lt;rol&gt;
/// dotnet run --project src/Intibak.Web -- personel-hesap rol &lt;personel no&gt; &lt;rol&gt;
/// </code>
/// Roller: KomisyonUyesi, KomisyonBaskani, BolumBaskani. Parola komut satırında verilmez; yıldızla gizlenerek iki kez sorulur
/// (girdi yönlendirilmişse ilk iki satırdan okunur). Parola hiçbir çıktıya veya günlüğe yazılmaz.
/// Çıkış kodu: 0 başarılı, 1 işlem/doğrulama hatası, 2 kullanım hatası.
/// </summary>
public static class PersonelHesapKomutu
{
    public const string Ad = "personel-hesap";

    private static readonly string Kullanim =
        $"Kullanım:{Environment.NewLine}" +
        $"  {Ad} ekle <personel no> \"<ad soyad>\" <rol>{Environment.NewLine}" +
        $"  {Ad} rol <personel no> <rol>{Environment.NewLine}" +
        $"Roller: {string.Join(", ", PersonelHesapKurallari.AtanabilirRoller)}";

    /// <param name="argumanlar">Komut adından sonraki argümanlar.</param>
    /// <param name="parolaOku">İstem metnini gösterip parolayı görünmeden okur.</param>
    public static async Task<int> CalistirAsync(IServiceProvider services, IReadOnlyList<string> argumanlar,
        Func<string, string?> parolaOku, TextWriter? cikti = null)
    {
        cikti ??= Console.Out;
        using var kapsam = services.CreateScope();
        var servis = kapsam.ServiceProvider.GetRequiredService<PersonelHesapServisi>();

        HesapSonucu sonuc;
        switch (argumanlar)
        {
            case ["ekle", var no, var adSoyad, var rol]:
                if (!PersonelHesapKurallari.AtanabilirMi(rol))
                {
                    await cikti.WriteLineAsync(PersonelHesapKurallari.RolHatasi(rol));
                    return 1;
                }
                var parola = parolaOku("Parola: ");
                var tekrar = parolaOku("Parola (tekrar): ");
                if (string.IsNullOrEmpty(parola) || parola != tekrar)
                {
                    await cikti.WriteLineAsync("Parolalar boş veya birbirinden farklı; hesap oluşturulmadı.");
                    return 1;
                }
                sonuc = await servis.EkleAsync(no, adSoyad, rol, parola);
                break;

            case ["rol", var no, var rol]:
                sonuc = await servis.RolDegistirAsync(no, rol);
                break;

            default:
                await cikti.WriteLineAsync(Kullanim);
                return 2;
        }

        foreach (var ileti in sonuc.Iletiler) await cikti.WriteLineAsync(ileti);
        if (!sonuc.Basarili) await cikti.WriteLineAsync("İşlem yapılmadı; veritabanında değişiklik yok.");
        return sonuc.Basarili ? 0 : 1;
    }

    /// <summary>
    /// Konsoldan parolayı okur; karakterlerin yerine yıldız gösterir, parolanın kendisi ekrana yazılmaz. Girdi yönlendirilmişse (ör. dosyadan) satırı olduğu gibi okur; parola
    /// yine komut satırında, kabuk geçmişinde veya çıktıda görünmez.
    /// </summary>
    public static string? KonsoldanParolaOku(string istem)
    {
        if (Console.IsInputRedirected) return Console.In.ReadLine();

        Console.Write(istem);
        var parola = new StringBuilder();
        while (true)
        {
            var tus = Console.ReadKey(intercept: true);
            if (tus.Key == ConsoleKey.Enter) break;
            if (tus.Key == ConsoleKey.Backspace)
            {
                if (parola.Length == 0) continue;
                parola.Length--;
                Console.Write("\b \b");
            }
            else if (!char.IsControl(tus.KeyChar))
            {
                parola.Append(tus.KeyChar);
                Console.Write('*');
            }
        }
        Console.WriteLine();
        return parola.ToString();
    }
}
