using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Kabul;

/// <summary>
/// Yönerge Md. 33 kabul testi 1: "Kurumsal e-posta onayı olmadan hesap açılmaz; profil bir kez doldurulur." Bu dosya
/// yalnızca SQL'siz kısmı sınar: geçersiz, süresi dolmuş veya başka amaçla üretilmiş doğrulama bağlantısı hesap açtırmaz.
/// SINIRLAR: geçerli bağlantıyla hesabın açılması, listede olmayan e-postaya bağlantı gitmemesi ve `EmailConfirmed`
/// bilgisi veritabanı gerektirir (`SqlServerOgrenciKayitTestleri`, bu ortamda atlanır). "Profil bir kez doldurulur"
/// kuralı (`OgrenciProfiliServisi.DuzenlenebilirMiAsync`) veritabanına bağlıdır ve burada SINANMAZ; kodun kuralı
/// "gönderilmiş başvuru yokken düzenlenebilir"dir (kullanıcı kararı 29.10.2026), yönergedeki "bir kez" ifadesinden farklıdır.
/// </summary>
public class KabulTest01HesapAcmaTestleri(KabulUygulamasi uygulama) : IClassFixture<KabulUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private const string Amac = "Intibak.OgrenciKaydi.v1"; // OgrenciKayitServisi'ndeki koruyucu amacıyla aynı (sürüm belirteci dahil).

    private string Kod(string amac, TimeSpan omur)
    {
        var koruyucu = uygulama.Uygulama.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(amac).ToTimeLimitedDataProtector();
        var yuk = JsonSerializer.Serialize(new { Eposta = "ogrenci@ogrenci.example.test", OgrenciNo = "100000401" });
        return koruyucu.Protect(yuk, DateTimeOffset.UtcNow.Add(omur));
    }

    private async Task<string> DogrulaPostAsync(HttpClient istemci, string kod)
    {
        var giris = await istemci.GetStringAsync("/Hesap/Giris", Iptal); // yalnızca anti-forgery belirteci için
        using var icerik = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Kod"] = kod,
            ["Sifre"] = Yetkilendirme.BellekKimlikUygulamasi.TestParolasi,
            ["SifreTekrari"] = Yetkilendirme.BellekKimlikUygulamasi.TestParolasi,
            ["__RequestVerificationToken"] = KabulUygulamasi.Belirtec(giris),
        });
        using var yanit = await istemci.PostAsync("/OgrenciKayit/Dogrula", icerik, Iptal);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        return WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));
    }

    public static TheoryData<string> GecersizKodlar => new() { "", "   ", "sahte-kod", new string('A', 5000) };

    [Theory]
    [MemberData(nameof(GecersizKodlar))]
    public async Task Kabul01_GecersizBaglantiParolaFormunuAcmaz(string kod)
    {
        using var istemci = uygulama.CerezliIstemci();

        var html = WebUtility.HtmlDecode(await istemci.GetStringAsync($"/OgrenciKayit/Dogrula?kod={Uri.EscapeDataString(kod)}", Iptal));

        Assert.Contains("Bağlantı kullanılamıyor", html);
        Assert.DoesNotContain("name=\"Sifre\"", html);
    }

    [Fact]
    public async Task Kabul01_BaglantisizDogrulamaIstegiParolaFormunuAcmaz()
    {
        using var istemci = uygulama.CerezliIstemci();

        var html = WebUtility.HtmlDecode(await istemci.GetStringAsync("/OgrenciKayit/Dogrula", Iptal));

        Assert.Contains("Bağlantı kullanılamıyor", html);
        Assert.DoesNotContain("name=\"Sifre\"", html);
    }

    [Fact]
    public async Task Kabul01_SuresiDolmusBaglantiylaHesapAcilmazVeGirisYapilamaz()
    {
        using var istemci = uygulama.CerezliIstemci();

        var sonuc = await DogrulaPostAsync(istemci, Kod(Amac, TimeSpan.FromMinutes(-1)));

        Assert.Contains("Bağlantı kullanılamıyor", sonuc);
        Assert.False(uygulama.Depo.Var("100000401"));
        using var giris = await Yetkilendirme.BellekKimlikUygulamasi.GirisYapAsync(istemci, "100000401");
        Assert.NotEqual(HttpStatusCode.Redirect, giris.StatusCode);
    }

    [Fact]
    public async Task Kabul01_BaskaAmacliUretilmisKodlaHesapAcilmaz()
    {
        using var istemci = uygulama.CerezliIstemci();

        var sonuc = await DogrulaPostAsync(istemci, Kod("baska.amac.v1", TimeSpan.FromHours(1)));

        Assert.Contains("Bağlantı kullanılamıyor", sonuc);
        Assert.False(uygulama.Depo.Var("100000401"));
    }
}
