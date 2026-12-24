using System.Text.RegularExpressions;
using Intibak.Web.Services;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Intibak.Tests.Yetkilendirme;

/// <summary>Güvenlik başlıkları, uygulamanın gerçek ara katman zinciri üzerinden doğrulanır (veritabanına gitmez).</summary>
public class GuvenlikBasliklariTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private HttpClient Istemci() => uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Theory]
    [InlineData("/Hesap/Giris")]
    [InlineData("/Hesap/SifremiUnuttum")]
    [InlineData("/Ogrenci")] // oturumsuz yönlendirme yanıtında da başlıklar bulunmalı
    [InlineData("/css/tokens.css")] // statik dosya
    [InlineData("/yok-boyle-bir-sayfa")] // 404
    public async Task BaslikliklarHerYanittaBulunur(string adres)
    {
        var yanit = await Istemci().GetAsync(adres, TestContext.Current.CancellationToken);

        Assert.Equal("nosniff", yanit.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", yanit.Headers.GetValues("X-Frame-Options").Single());
        Assert.True(yanit.Headers.Contains("Referrer-Policy"));
        Assert.True(yanit.Headers.Contains("Permissions-Policy"));

        var csp = yanit.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.Contains("object-src 'none'", csp);
        Assert.Contains("base-uri 'self'", csp);
        Assert.Contains("form-action 'self'", csp);
        Assert.DoesNotContain("script-src 'self' 'unsafe-inline'", csp);
        Assert.DoesNotContain("unsafe-eval", csp);
    }

    [Fact]
    public async Task GirisSayfasindaNonceSuzSatirIciBetikYoktur()
    {
        var yanit = await Istemci().GetAsync("/Hesap/Giris", TestContext.Current.CancellationToken);
        // Razor nonce'taki + ve = karakterlerini HTML kodlar; tarayıcı çözer, test de çözerek karşılaştırır.
        var html = System.Net.WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var csp = yanit.Headers.GetValues("Content-Security-Policy").Single();

        var nonce = Regex.Match(csp, "'nonce-([^']+)'").Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(nonce));

        // Giriş düzeni tema betiğini içermez; yine de her <script> ya src taşımalı ya da bu yanıtın nonce'unu.
        foreach (Match betik in Regex.Matches(html, "<script(?<nitelik>[^>]*)>"))
        {
            var nitelik = betik.Groups["nitelik"].Value;
            Assert.True(nitelik.Contains("src=") || nitelik.Contains($"nonce=\"{nonce}\""), $"Nonce'suz satır içi betik: {betik.Value}");
        }
    }

    [Fact]
    public async Task NonceHerIstekteDegisir()
    {
        var istemci = Istemci();
        var ilk = (await istemci.GetAsync("/Hesap/Giris", TestContext.Current.CancellationToken)).Headers.GetValues("Content-Security-Policy").Single();
        var ikinci = (await istemci.GetAsync("/Hesap/Giris", TestContext.Current.CancellationToken)).Headers.GetValues("Content-Security-Policy").Single();

        Assert.NotEqual(ilk, ikinci);
    }

    [Fact]
    public void PolitikaDisKaynakIzniVermez()
    {
        var csp = GuvenlikBasliklari.PolitikaOlustur("abc");

        Assert.DoesNotContain("http:", csp);
        Assert.DoesNotContain("https:", csp);
        Assert.DoesNotContain(" *", csp);
        Assert.Contains("'nonce-abc'", csp);
    }
}
