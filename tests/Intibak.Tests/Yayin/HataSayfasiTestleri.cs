using System.Net;
using System.Text.RegularExpressions;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Domain;

namespace Intibak.Tests.Yayin;

/// <summary>Gövdesiz 404/400 yanıtlarının sade Türkçe sayfası; gerçek ara katman zinciriyle, veritabanısız.</summary>
public class HataSayfasiTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    private async Task<HttpClient> PersonelAsync()
    {
        if (!uygulama.Depo.Var("40200")) await uygulama.HesapOlusturAsync("40200", Roller.KomisyonUyesi);
        var istemci = uygulama.CerezliIstemci();
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, "40200")).StatusCode);
        return istemci;
    }

    private static async Task<string> SayfaAsync(HttpResponseMessage yanit, HttpStatusCode kod)
    {
        Assert.Equal(kod, yanit.StatusCode);
        Assert.Equal("text/html", yanit.Content.Headers.ContentType?.MediaType);
        Assert.True(yanit.Headers.CacheControl?.NoStore);
        var html = WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));
        Assert.Contains("<html lang=\"tr\">", html);
        Assert.Contains("href=\"#icerik\">İçeriğe geç</a>", html);
        Assert.Contains("<main id=\"icerik\"", html);
        Assert.Contains("<a href=\"/\">Ana sayfaya dön</a>", html);

        // CSP: satır içi betikler bu yanıtın nonce'unu taşır.
        var nonce = Regex.Match(yanit.Headers.GetValues("Content-Security-Policy").Single(), "'nonce-([^']+)'").Groups[1].Value;
        Assert.NotEmpty(nonce);
        Assert.All(Regex.Matches(html, "<script(?<n>[^>]*)>"), b =>
            Assert.True(b.Groups["n"].Value.Contains("src=") || b.Groups["n"].Value.Contains($"nonce=\"{nonce}\"")));
        return html;
    }

    private static string Yalin(string html) => Regex.Replace(html, "nonce=\"[^\"]+\"", "");

    [Fact]
    public async Task OlmayanVeGizliKayitAyniSayfayiGorur()
    {
        using var istemci = await PersonelAsync();
        var sayfalar = new List<string>();
        foreach (var adres in new[] { "/Bolum/Basvurular/Ayrinti/99", "/Bolum/Basvurular/Ayrinti/2", "/yok-boyle-bir-sayfa" })
        {
            using var yanit = await istemci.GetAsync(adres, Iptal);
            sayfalar.Add(Yalin(await SayfaAsync(yanit, HttpStatusCode.NotFound)));
        }
        Assert.Contains("Sayfa bulunamadı", sayfalar[0]);
        Assert.All(sayfalar, s => Assert.Equal(sayfalar[0], s)); // taslağın varlığı sızmaz
    }

    [Fact]
    public async Task HataSayfasiDogrudanAcilirsaBulunamadiDoner()
    {
        using var yanit = await uygulama.CerezliIstemci().GetAsync("/Home/Durum", Iptal);
        Assert.Contains("Sayfa bulunamadı", await SayfaAsync(yanit, HttpStatusCode.NotFound));
    }

    [Theory]
    [InlineData("/Hesap/Giris")]
    [InlineData("/Bolum/Basvurular/KomisyonNotuKaydet/1")]
    public async Task BelirtecsizPostReddedilirVeHataSayfasiGosterilir(string adres)
    {
        using var istemci = await PersonelAsync();
        using var yanit = await istemci.PostAsync(adres, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Not"] = "x", ["KullaniciNo"] = "40200", ["Sifre"] = "gizli-deger", ["id"] = "404",
        }), Iptal);

        var html = await SayfaAsync(yanit, HttpStatusCode.BadRequest);
        Assert.Contains("İstek tamamlanamadı", html);
        Assert.DoesNotContain("gizli-deger", html);
    }

    [Fact]
    public async Task PostIleBulunamayanKayit404Kalir()
    {
        using var istemci = await PersonelAsync();
        // Belirteç oturumdaki kullanıcıya bağlıdır; panel sayfasındaki formdan alınır.
        var panel = await istemci.GetStringAsync("/Bolum/Basvurular/Ayrinti/1", Iptal);
        var belirtec = WebUtility.HtmlDecode(Regex.Match(panel, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.NotEmpty(belirtec);
        using var yanit = await istemci.PostAsync("/Bolum/Basvurular/KomisyonNotuKaydet/2",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = belirtec }), Iptal);
        Assert.Contains("Sayfa bulunamadı", await SayfaAsync(yanit, HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task OturumsuzIstekHataSayfasiDegilGirisYonlendirmesiAlir()
    {
        using var yanit = await uygulama.CerezliIstemci().GetAsync("/Bolum/Basvurular/Ayrinti/1", Iptal);
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
    }
}
