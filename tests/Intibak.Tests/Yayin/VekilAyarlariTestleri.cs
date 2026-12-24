using System.Net;
using Intibak.Web.Services.Yayin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Intibak.Tests.Yayin;

/// <summary>ForwardedHeaders yapılandırması (AŞ8): ayrıştırma, güvenli varsayılan ve gerçek ara katman davranışı. Veritabanına gitmez.</summary>
public class VekilAyarlariTestleri
{
    internal static IConfiguration Ayarlar(params (string Anahtar, string? Deger)[] girdiler) =>
        new ConfigurationBuilder().AddInMemoryCollection(girdiler.Select(g => new KeyValuePair<string, string?>(g.Anahtar, g.Deger))).Build();

    [Fact]
    public void YapilandirmaYoksaOzellikKapaliDir()
    {
        Assert.Null(VekilAyarlari.Oku(Ayarlar()));
        Assert.Null(VekilAyarlari.Oku(Ayarlar(("ForwardedHeaders:KnownProxies:0", ""), ("ForwardedHeaders:KnownNetworks:0", "  "))));
    }

    [Fact]
    public void VekilVeAglariOkur()
    {
        var ayar = VekilAyarlari.Oku(Ayarlar(
            ("ForwardedHeaders:KnownProxies:0", "10.0.0.5"),
            ("ForwardedHeaders:KnownProxies:1", " 2001:db8::1 "),
            ("ForwardedHeaders:KnownNetworks:0", "10.0.1.0/24"),
            ("ForwardedHeaders:ForwardLimit", "2")));

        Assert.NotNull(ayar);
        Assert.Equal([IPAddress.Parse("10.0.0.5"), IPAddress.Parse("2001:db8::1")], ayar.Vekiller);
        Assert.Equal("10.0.1.0/24", Assert.Single(ayar.Aglar).ToString());
        Assert.Equal(2, ayar.SinirSayisi);
    }

    [Fact]
    public void OrtamDegiskeniGibiTekMetinNoktaliVirgulleAyrilir()
    {
        var ayar = VekilAyarlari.Oku(Ayarlar(("ForwardedHeaders:KnownProxies", "10.0.0.5;10.0.0.6, 10.0.0.7")));

        Assert.NotNull(ayar);
        Assert.Equal(3, ayar.Vekiller.Count);
        Assert.Equal(1, ayar.SinirSayisi);
    }

    [Theory]
    [InlineData("KnownProxies", "*")]
    [InlineData("KnownProxies", "vekil.ornek.edu.tr")]
    [InlineData("KnownProxies", "0.0.0.0")]
    [InlineData("KnownProxies", "::")]
    [InlineData("KnownNetworks", "0.0.0.0/0")]
    [InlineData("KnownNetworks", "::/0")]
    [InlineData("KnownNetworks", "10.0.0.5")]
    [InlineData("KnownNetworks", "10.0.0.0/33")]
    public void GecersizVeyaTumAdresleriKapsayanDegerReddedilir(string anahtar, string deger)
    {
        var hata = Assert.Throws<InvalidOperationException>(() => VekilAyarlari.Oku(Ayarlar(($"ForwardedHeaders:{anahtar}:0", deger))));
        Assert.Contains($"ForwardedHeaders:{anahtar}", hata.Message);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("6")]
    [InlineData("-1")]
    [InlineData("bir")]
    public void SinirSayisiGecersizseReddedilir(string sinir)
    {
        var hata = Assert.Throws<InvalidOperationException>(() => VekilAyarlari.Oku(Ayarlar(
            ("ForwardedHeaders:KnownProxies:0", "10.0.0.5"), ("ForwardedHeaders:ForwardLimit", sinir))));
        Assert.Contains("ForwardLimit", hata.Message);
    }

    [Fact]
    public void SecenekleriYalnizcaVerilenVekillereGuvenecekBicimdeAyarlar()
    {
        var secenekler = new ForwardedHeadersOptions();
        Assert.NotEmpty(secenekler.KnownProxies); // varsayılan: geri döngü adresi

        VekilAyarlari.Oku(Ayarlar(("ForwardedHeaders:KnownProxies:0", "10.0.0.5"), ("ForwardedHeaders:KnownNetworks:0", "10.0.1.0/24")))!
            .Uygula(secenekler);

        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, secenekler.ForwardedHeaders);
        Assert.Equal(1, secenekler.ForwardLimit);
        Assert.Equal([IPAddress.Parse("10.0.0.5")], secenekler.KnownProxies);
        Assert.Equal("10.0.1.0/24", Assert.Single(secenekler.KnownIPNetworks).ToString());
    }

    // ---- Gerçek ara katman: sahte uzak adresle, bellekte TestServer ----

    private static async Task<(string UzakAdres, string Sema, string Host)> IstekGonderAsync(
        VekilAyarlari ayar, string uzakAdres, Dictionary<string, string> basliklar)
    {
        using var host = await new HostBuilder()
            .ConfigureWebHost(w => w
                .UseTestServer()
                .ConfigureServices(s => s.Configure<ForwardedHeadersOptions>(ayar.Uygula))
                .Configure(app =>
                {
                    app.Use((context, next) =>
                    {
                        context.Connection.RemoteIpAddress = IPAddress.Parse(uzakAdres);
                        return next(context);
                    });
                    app.UseForwardedHeaders();
                    app.Run(context => context.Response.WriteAsync(
                        $"{context.Connection.RemoteIpAddress}|{context.Request.Scheme}|{context.Request.Host}"));
                }))
            .StartAsync(TestContext.Current.CancellationToken);

        using var istemci = host.GetTestClient();
        using var istek = new HttpRequestMessage(HttpMethod.Get, "http://intibak.test/");
        foreach (var (ad, deger) in basliklar) istek.Headers.Add(ad, deger);
        var metin = await (await istemci.SendAsync(istek, TestContext.Current.CancellationToken))
            .Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var parcalar = metin.Split('|');
        return (parcalar[0], parcalar[1], parcalar[2]);
    }

    private static VekilAyarlari TekVekil(string adres = "10.0.0.5", string? ag = null, string sinir = "1") =>
        VekilAyarlari.Oku(ag is null
            ? Ayarlar(("ForwardedHeaders:KnownProxies:0", adres), ("ForwardedHeaders:ForwardLimit", sinir))
            : Ayarlar(("ForwardedHeaders:KnownNetworks:0", ag), ("ForwardedHeaders:ForwardLimit", sinir)))!;

    [Fact]
    public async Task BilinenVekildenGelenIstegiGercekIstemciAdresiVeHttpsSemasiylaOkur()
    {
        var (adres, sema, _) = await IstekGonderAsync(TekVekil(), "10.0.0.5",
            new() { ["X-Forwarded-For"] = "203.0.113.7", ["X-Forwarded-Proto"] = "https" });

        Assert.Equal("203.0.113.7", adres);
        Assert.Equal("https", sema);
    }

    [Fact]
    public async Task BilinenAgdanGelenIstegeDeGuvenilir()
    {
        var (adres, sema, _) = await IstekGonderAsync(TekVekil(ag: "10.0.1.0/24"), "10.0.1.77",
            new() { ["X-Forwarded-For"] = "203.0.113.7", ["X-Forwarded-Proto"] = "https" });

        Assert.Equal("203.0.113.7", adres);
        Assert.Equal("https", sema);
    }

    [Theory]
    [InlineData("192.0.2.9")]   // listede olmayan adres
    [InlineData("127.0.0.1")]   // varsayılan geri döngü güveni kaldırıldı
    public async Task BilinmeyenKaynaktanGelenUstbilgilerYokSayilir(string uzakAdres)
    {
        var (adres, sema, _) = await IstekGonderAsync(TekVekil(), uzakAdres,
            new() { ["X-Forwarded-For"] = "203.0.113.7", ["X-Forwarded-Proto"] = "https" });

        Assert.Equal(uzakAdres, adres);
        Assert.Equal("http", sema);
    }

    [Fact]
    public async Task ForwardedHostUstbilgisiIslenmez()
    {
        var (_, _, host) = await IstekGonderAsync(TekVekil(), "10.0.0.5",
            new() { ["X-Forwarded-For"] = "203.0.113.7", ["X-Forwarded-Host"] = "saldirgan.example" });

        Assert.Equal("intibak.test", host);
    }

    [Fact]
    public async Task SinirBirkenSahteZincirinSolTarafiGecmez()
    {
        // İstemci kendisi "X-Forwarded-For: 1.1.1.1" ekleyip vekile gönderdi; vekil gerçek istemciyi sona ekledi.
        var (adres, _, _) = await IstekGonderAsync(TekVekil(), "10.0.0.5",
            new() { ["X-Forwarded-For"] = "1.1.1.1, 203.0.113.7" });

        Assert.Equal("203.0.113.7", adres);
    }

    // ---- Program bağlantısı: yapılandırma verilince https yönlendirme döngüsü olmamalı ----

    private sealed class VekilliUygulama(Dictionary<string, string?> ayarlar, string uzakAdres) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:IntibakOtomasyonu", "Server=veritabani-yok.invalid;Database=Yok;Connect Timeout=1");
            builder.UseSetting("HTTPS_PORT", "443");
            foreach (var (anahtar, deger) in ayarlar) builder.UseSetting(anahtar, deger);
            builder.ConfigureTestServices(s => s.AddTransient<IStartupFilter>(_ => new UzakAdresFiltresi(IPAddress.Parse(uzakAdres))));
        }
    }

    private sealed class UzakAdresFiltresi(IPAddress adres) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, sonraki) =>
            {
                context.Connection.RemoteIpAddress = adres;
                return sonraki(context);
            });
            next(app);
        };
    }

    private static async Task<HttpResponseMessage> HttpIstegiAsync(WebApplicationFactory<Program> uygulama, bool vekilUstbilgisi)
    {
        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var istek = new HttpRequestMessage(HttpMethod.Get, "http://intibak.test/Hesap/Giris");
        if (vekilUstbilgisi)
        {
            istek.Headers.Add("X-Forwarded-For", "203.0.113.7");
            istek.Headers.Add("X-Forwarded-Proto", "https");
        }
        return await istemci.SendAsync(istek, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task VekilYapilandirilmisVeGuvenilirseHttpsYonlendirmeDongusuOlmaz()
    {
        await using var uygulama = new VekilliUygulama(new() { ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.5" }, "10.0.0.5");

        using var yanit = await HttpIstegiAsync(uygulama, vekilUstbilgisi: true);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
    }

    [Fact]
    public async Task VekilYapilandirilmamisSaUstbilgiSahtelenemezVeHttpYonlendirilir()
    {
        await using var uygulama = new VekilliUygulama(new(),"10.0.0.5");

        using var yanit = await HttpIstegiAsync(uygulama, vekilUstbilgisi: true);

        Assert.Equal(HttpStatusCode.TemporaryRedirect, yanit.StatusCode);
        Assert.StartsWith("https://intibak.test/", yanit.Headers.Location!.ToString());
    }

    [Fact]
    public async Task VekilYapilandirilmisAmaKaynakBilinmiyorsaUstbilgiYokSayilir()
    {
        await using var uygulama = new VekilliUygulama(new() { ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.5" }, "192.0.2.9");

        using var yanit = await HttpIstegiAsync(uygulama, vekilUstbilgisi: true);

        Assert.Equal(HttpStatusCode.TemporaryRedirect, yanit.StatusCode);
    }
}
