using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Intibak.Tests.Yetkilendirme;

/// <summary>
/// İstekteki başlıklardan kimlik kuran test kimlik doğrulaması. Yalnızca testlerde kullanılır; veritabanına gitmez.
/// Başlık yoksa oturumsuz sayılır.
/// </summary>
public sealed class TestKimligi(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e)
    : AuthenticationHandler<AuthenticationSchemeOptions>(o, l, e)
{
    public const string Sema = "Test";
    public const string NoBasligi = "X-Test-OgrenciNo";
    public const string AdBasligi = "X-Test-AdSoyad";
    public const string RolBasligi = "X-Test-Rol";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(NoBasligi, out var no)) return Task.FromResult(AuthenticateResult.NoResult());

        List<Claim> talepler =
        [
            new(ClaimTypes.NameIdentifier, $"id-{no}"),
            new(ClaimTypes.Name, no.ToString()),
            new(ClaimTypes.Role, Request.Headers.TryGetValue(RolBasligi, out var rol) ? rol.ToString() : Roller.Ogrenci),
        ];
        if (Request.Headers.TryGetValue(AdBasligi, out var ad)) talepler.Add(new(KimlikTalepleri.AdSoyad, ad.ToString()));

        var kimlik = new ClaimsPrincipal(new ClaimsIdentity(talepler, Sema));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(kimlik, Sema)));
    }
}

public sealed class KimlikliTestUygulamasi : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:IntibakOtomasyonu", "Server=veritabani-yok.invalid;Database=Yok;Connect Timeout=1");
        builder.ConfigureTestServices(services => services
            .AddSingleton<OgrenciIletiKaynagi>(_ => (_, _) => Task.FromResult<BasvuruAlindiIletisi?>(null))
            .AddAuthentication(o =>
            {
                o.DefaultAuthenticateScheme = TestKimligi.Sema;
                o.DefaultChallengeScheme = TestKimligi.Sema;
            })
            .AddScheme<AuthenticationSchemeOptions, TestKimligi>(TestKimligi.Sema, null));
    }
}

public class OturumOgrencisiTestleri(KimlikliTestUygulamasi uygulama) : IClassFixture<KimlikliTestUygulamasi>
{
    private static ClaimsPrincipal Kullanici(string no, string? ad) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, no), .. ad is null ? [] : new[] { new Claim(KimlikTalepleri.AdSoyad, ad) }],
            "Test"));

    [Fact]
    public void OzetOturumdakiKullanicidanGelir()
    {
        var ozet = OturumOgrencisi.Ozet(Kullanici("999900002", "Sentetik Öğrenci"));

        Assert.Equal("999900002", ozet.OgrenciNo);
        Assert.Equal("Sentetik Öğrenci", ozet.AdSoyad);
    }

    [Fact]
    public void AdSoyadTalebiYoksaNumaraGosterilir()
    {
        var ozet = OturumOgrencisi.Ozet(Kullanici("999900003", null));
        Assert.Equal(("999900003", "999900003"), (ozet.OgrenciNo, ozet.AdSoyad));
    }

    // Uygulamanın gerçek görünümü: Yaz okulu sayfası (henüz yer tutucu) veritabanı kullanmaz; Belgelerim artık veritabanına bağlı olduğu için kullanılamaz; headbar giriş yapan öğrencinin kaydını göstermeli.
    [Theory]
    [InlineData("999900001", "Sentetik Birinci")]
    [InlineData("999900002", "Sentetik İkinci")]
    public async Task HeadbarGirisYapanOgrencininNumarasiniGosterir(string no, string ad)
    {
        var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var istek = new HttpRequestMessage(HttpMethod.Get, "/Ogrenci/Basvurularim/YazOkulu");
        istek.Headers.Add(TestKimligi.NoBasligi, no);
        istek.Headers.Add(TestKimligi.AdBasligi, Uri.EscapeDataString(ad));

        var yanit = await istemci.SendAsync(istek, TestContext.Current.CancellationToken);
        var html = await yanit.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var bilgi = UstBilgi(html);
        Assert.Contains(no, bilgi);
        Assert.DoesNotContain("231201001", html); // eski sabit örnek numara
        // Diğer öğrencinin numarası bu yanıtta yer almaz.
        Assert.DoesNotContain(no == "999900001" ? "999900002" : "999900001", html);
    }

    // Headbar'daki ".ust-ogrenci-bilgi" satırı (öğrenci no · GANO).
    private static string UstBilgi(string html)
    {
        var bas = html.IndexOf("ust-ogrenci-bilgi", StringComparison.Ordinal);
        Assert.True(bas >= 0, "Headbar öğrenci bilgisi bulunamadı.");
        return html.Substring(bas, Math.Min(200, html.Length - bas));
    }
}
