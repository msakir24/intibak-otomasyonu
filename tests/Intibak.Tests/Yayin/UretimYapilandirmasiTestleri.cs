using System.Net;
using Intibak.Web.Services.Yayin;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Intibak.Tests.Yayin;

/// <summary>
/// Production yapılandırması (AŞ8): AllowedHosts kısıtı, Data Protection anahtar klasörü zorunluluğu, HSTS.
/// Gerçek <c>appsettings.Production.json</c> dosyası kaynak klasöründen okunur. Veritabanına gitmez.
/// </summary>
public class UretimYapilandirmasiTestleri
{
    private const string GercekGibiAlanAdi = "intibak.kurum-ornegi.test";

    private static string GecerliKlasor => Path.Combine(Path.GetTempPath(), "intibak-test-anahtarlar");

    private static IConfiguration Ayarlar(params (string Anahtar, string? Deger)[] girdiler) => VekilAyarlariTestleri.Ayarlar(girdiler);

    private static IConfiguration GecerliAyarlar() => Ayarlar(
        ("AllowedHosts", GercekGibiAlanAdi), (VeriKorumaAyarlari.AnahtarKlasoruAnahtari, GecerliKlasor));

    private sealed class OrtamSahte(string ad) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = ad;
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    // Derleme çıktısı (artifacts yolu) depo dışında olabildiği için konum, bu test dosyasının kaynak yolundan bulunur.
    private static string KaynakDosyasi(string ad, [System.Runtime.CompilerServices.CallerFilePath] string testDosyasi = "")
    {
        for (var klasor = new DirectoryInfo(Path.GetDirectoryName(testDosyasi)!); klasor is not null; klasor = klasor.Parent)
        {
            var yol = Path.Combine(klasor.FullName, "src", "Intibak.Web", ad);
            if (File.Exists(yol)) return yol;
        }
        throw new FileNotFoundException($"{ad} kaynak klasöründe bulunamadı.");
    }

    // ---- Denetim kuralları ----

    [Fact]
    public void GecerliUretimAyarlariSorunsuzdur() => Assert.Empty(UretimOnKosullari.Denetle(GecerliAyarlar()));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("*")]
    [InlineData("intibak.ornek.edu.tr;*")]
    [InlineData("intibak.yer-tutucu.example")]
    [InlineData("intibak.ornek.edu.tr; INTIBAK.YER-TUTUCU.example")]
    public void AllowedHostsGercekAlanAdiDegilseSorunBildirilir(string? deger)
    {
        var sorunlar = UretimOnKosullari.Denetle(Ayarlar(("AllowedHosts", deger), (VeriKorumaAyarlari.AnahtarKlasoruAnahtari, GecerliKlasor)));

        Assert.Contains(sorunlar, s => s.StartsWith("AllowedHosts"));
    }

    [Fact]
    public void BirdenFazlaGercekAlanAdiKabulEdilir() =>
        Assert.Empty(UretimOnKosullari.Denetle(Ayarlar(
            ("AllowedHosts", "intibak.ornek.edu.tr;intibak2.ornek.edu.tr"), (VeriKorumaAyarlari.AnahtarKlasoruAnahtari, GecerliKlasor))));

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("anahtarlar")] // bağıl yol
    [InlineData("D:\\yer-tutucu\\IntibakVeri\\DataProtection")]
    public void AnahtarKlasoruTamVeGercekDegilseSorunBildirilir(string? deger)
    {
        var sorunlar = UretimOnKosullari.Denetle(Ayarlar(("AllowedHosts", GercekGibiAlanAdi), (VeriKorumaAyarlari.AnahtarKlasoruAnahtari, deger)));

        Assert.Contains(sorunlar, s => s.StartsWith(VeriKorumaAyarlari.AnahtarKlasoruAnahtari));
    }

    [Fact]
    public void ZorunluYalnizcaProductionDaAcilisiDurdurur()
    {
        var kotu = Ayarlar(("AllowedHosts", "*"));

        var hata = Assert.Throws<InvalidOperationException>(() => UretimOnKosullari.Zorunlu(kotu, new OrtamSahte(Environments.Production)));
        Assert.Contains("AllowedHosts", hata.Message);
        Assert.Contains("DataProtection:AnahtarKlasoru", hata.Message);

        foreach (var ortam in new[] { Environments.Development, Environments.Staging, "Testing", "Demo" })
            UretimOnKosullari.Zorunlu(kotu, new OrtamSahte(ortam)); // fırlatmaz

        UretimOnKosullari.Zorunlu(GecerliAyarlar(), new OrtamSahte(Environments.Production)); // fırlatmaz
    }

    // ---- Örnek üretim dosyası ----

    [Fact]
    public void ProductionDosyasiAllowedHostsKisitiniGetirirVeYerTutucuIcerir()
    {
        var yapilandirma = new ConfigurationBuilder()
            .AddJsonFile(KaynakDosyasi("appsettings.json"), optional: false)
            .AddJsonFile(KaynakDosyasi("appsettings.Production.json"), optional: false)
            .Build();

        Assert.NotEqual("*", yapilandirma["AllowedHosts"]);
        Assert.Contains(UretimOnKosullari.YerTutucuIzi, yapilandirma["AllowedHosts"]!, StringComparison.OrdinalIgnoreCase);
        // Hiç düzenlenmeden dağıtılırsa uygulama sessizce yanlış çalışmaz; yer tutucu hatasıyla açılmaz.
        var sorunlar = UretimOnKosullari.Denetle(yapilandirma);
        Assert.Equal(2, sorunlar.Count);
        Assert.All(sorunlar, s => Assert.Contains("yer tutucu", s));
    }

    [Fact]
    public void ProductionDosyasiGizliBilgiIcermez()
    {
        var metin = File.ReadAllText(KaynakDosyasi("appsettings.Production.json"));

        foreach (var yasak in new[] { "Password", "Parola\":", "Pwd=", "Server=", "Trusted_Connection", "ConnectionStrings\"" })
            Assert.DoesNotContain(yasak, metin, StringComparison.OrdinalIgnoreCase);

        var yapilandirma = new ConfigurationBuilder().AddJsonFile(KaynakDosyasi("appsettings.Production.json"), optional: false).Build();
        Assert.Null(yapilandirma.GetSection("ConnectionStrings").Value);
        Assert.Empty(yapilandirma.GetSection("ConnectionStrings").GetChildren());
        // Vekil listesi örnekte boş: güvenli varsayılan (ForwardedHeaders kapalı) değişmeden kalır.
        Assert.Null(VekilAyarlari.Oku(yapilandirma));
    }

    // ---- HSTS süresi ----

    [Theory]
    [InlineData(null, 30)]
    [InlineData("", 30)]
    [InlineData("7", 7)]
    [InlineData("365", 365)]
    [InlineData("730", 730)]
    public void HstsSuresiYapilandirmadanOkunur(string? deger, int beklenenGun)
    {
        var secenekler = new Microsoft.AspNetCore.HttpsPolicy.HstsOptions();

        HstsAyarlari.Uygula(secenekler, Ayarlar((HstsAyarlari.SureAnahtari, deger)));

        Assert.Equal(TimeSpan.FromDays(beklenenGun), secenekler.MaxAge);
        Assert.False(secenekler.IncludeSubDomains);
        Assert.False(secenekler.Preload);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("731")]
    [InlineData("bir yıl")]
    public void GecersizHstsSuresiReddedilir(string deger) =>
        Assert.Throws<InvalidOperationException>(() => HstsAyarlari.Uygula(new Microsoft.AspNetCore.HttpsPolicy.HstsOptions(), Ayarlar((HstsAyarlari.SureAnahtari, deger))));

    // ---- Gerçek uygulama, Production ortamı ----

    private sealed class UretimUygulamasi(Dictionary<string, string?> ayarlar) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Production);
            builder.UseSetting("ConnectionStrings:IntibakOtomasyonu", "Server=veritabani-yok.invalid;Database=Yok;Connect Timeout=1");
            // Dosya yapılandırması (appsettings.Production.json yer tutucuları) bu testte devreye girmesin diye üzerine yazılır.
            foreach (var (anahtar, deger) in ayarlar) builder.UseSetting(anahtar, deger);
        }
    }

    private static HttpClient HttpsIstemci(WebApplicationFactory<Program> uygulama) =>
        uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri($"https://{GercekGibiAlanAdi}") });

    [Fact]
    public void ProductionAllowedHostsYildizkenAcilmaz()
    {
        using var uygulama = new UretimUygulamasi(new()
        {
            ["AllowedHosts"] = "*",
            [VeriKorumaAyarlari.AnahtarKlasoruAnahtari] = GecerliKlasor,
        });

        var hata = Assert.ThrowsAny<Exception>(() => uygulama.CreateClient());
        Assert.Contains("AllowedHosts", hata.ToString());
    }

    [Fact]
    public async Task ProductionGecerliAyarlarlaAcilirHstsYazarVeBaskaHostuReddeder()
    {
        var anahtarKlasoru = Path.Combine(Path.GetTempPath(), "intibak-uretim-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var uygulama = new UretimUygulamasi(new()
            {
                ["AllowedHosts"] = GercekGibiAlanAdi,
                [VeriKorumaAyarlari.AnahtarKlasoruAnahtari] = anahtarKlasoru,
                [HstsAyarlari.SureAnahtari] = "365",
            });

            using var istemci = HttpsIstemci(uygulama);
            using var yanit = await istemci.GetAsync("/Hesap/Giris", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            Assert.Equal("max-age=31536000", yanit.Headers.GetValues("Strict-Transport-Security").Single());

            // Giriş formu anti-forgery belirteci üretir; bu, anahtarın kalıcı klasöre yazılmasını gerektirir.
            Assert.NotEmpty(Directory.GetFiles(anahtarKlasoru, "key-*.xml"));

            // AllowedHosts dışındaki Host reddedilir.
            using var yabanci = new HttpRequestMessage(HttpMethod.Get, "/Hesap/Giris");
            yabanci.Headers.Host = "saldirgan.example";
            using var reddedilen = await istemci.SendAsync(yabanci, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, reddedilen.StatusCode);
        }
        finally
        {
            if (Directory.Exists(anahtarKlasoru)) Directory.Delete(anahtarKlasoru, recursive: true);
        }
    }

    [Fact]
    public async Task ProductionHttpIstegiHttpsYonlendirilir()
    {
        var anahtarKlasoru = Path.Combine(Path.GetTempPath(), "intibak-uretim-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var uygulama = new UretimUygulamasi(new()
            {
                ["AllowedHosts"] = GercekGibiAlanAdi,
                [VeriKorumaAyarlari.AnahtarKlasoruAnahtari] = anahtarKlasoru,
                ["HTTPS_PORT"] = "443",
            });

            using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri($"http://{GercekGibiAlanAdi}"),
            });
            using var yanit = await istemci.GetAsync("/Hesap/Giris", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.TemporaryRedirect, yanit.StatusCode);
            Assert.Equal($"https://{GercekGibiAlanAdi}/Hesap/Giris", yanit.Headers.Location!.ToString());
        }
        finally
        {
            if (Directory.Exists(anahtarKlasoru)) Directory.Delete(anahtarKlasoru, recursive: true);
        }
    }
}
