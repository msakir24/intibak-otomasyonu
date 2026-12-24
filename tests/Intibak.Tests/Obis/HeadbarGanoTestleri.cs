using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Services.Obis;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Obis;

/// <summary>
/// Gerçek headbar görünümü. Kaynak olarak yalnızca sentetik sahte uygulamalar
/// kaydedilir; ağa/veritabanına gidilmez.
/// </summary>
public class HeadbarGanoTestleri(KimlikliTestUygulamasi uygulama) : IClassFixture<KimlikliTestUygulamasi>
{
    private sealed class SahteKaynak(GanoSonucu sonuc) : IOgrenciBilgiKaynagi
    {
        public Task<GanoSonucu> GanoGetirAsync(string ogrenciNo, CancellationToken iptal = default) => Task.FromResult(sonuc);
    }

    // Tam sayfa, öğrenci sayfalarının veritabanı kullanması yüzünden testte açılamaz; bu yüzden headbar parçası gerçek Razor
    // motoruyla, gerçek DI kapsamıyla tek başına çizilir (öğrenci sayfalarının hepsinde aynı parça kullanılır).
    private async Task<string> UstBilgiAsync(IOgrenciBilgiKaynagi? kaynak)
    {
        var fabrika = kaynak is null
            ? uygulama // DI'da kaynak kaydı yok (bugünkü durum)
            : uygulama.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(kaynak)));

        using var kapsam = fabrika.Services.CreateScope();
        var http = new DefaultHttpContext { RequestServices = kapsam.ServiceProvider };
        http.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "999900001"), new Claim(KimlikTalepleri.AdSoyad, "Sentetik Birinci")], "Test"));
        // Uç nokta olmadan bağlantı üreticisi klasik yönlendirmeye düşer; boş bir uç nokta uç nokta yönlendirmesini seçtirir.
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(), "headbar-testi"));
        var rota = new RouteData();
        rota.Values["area"] = "Ogrenci";
        rota.Values["controller"] = "Belgelerim";
        var eylem = new ActionContext(http, rota, new ActionDescriptor());

        var motor = kapsam.ServiceProvider.GetRequiredService<IRazorViewEngine>();
        var gorunum = motor.GetView(null, "/Areas/Ogrenci/Views/Shared/_Headbar.cshtml", isMainPage: false);
        Assert.True(gorunum.Success, "Headbar görünümü bulunamadı.");

        var yazici = new StringWriter();
        var baglam = new ViewContext(eylem, gorunum.View,
            new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()),
            new TempDataDictionary(http, kapsam.ServiceProvider.GetRequiredService<ITempDataProvider>()),
            yazici, new HtmlHelperOptions());
        await gorunum.View.RenderAsync(baglam);
        var html = yazici.ToString();

        var bas = html.IndexOf("ust-ogrenci-bilgi", StringComparison.Ordinal);
        Assert.True(bas >= 0, "Headbar öğrenci bilgisi bulunamadı.");
        var son = html.IndexOf("<button", bas, StringComparison.Ordinal);
        Assert.True(son > bas, "Headbar tema düğmesi bulunamadı.");

        var parca = Regex.Replace(html[bas..son], "<[^>]*>", " ");
        parca = WebUtility.HtmlDecode(parca);
        return Regex.Replace(parca, @"\s+", " ").Trim();
    }

    [Fact]
    public async Task KaynakKayitliDegilseGanoAlaniYoktur()
    {
        var metin = await UstBilgiAsync(null);

        Assert.DoesNotContain("GANO", metin);
        Assert.DoesNotContain("3,12", metin); // eski sahte örnek değer
        Assert.DoesNotContain("·", metin);
        Assert.Contains("999900001", metin);
    }

    [Fact]
    public async Task KapaliKaynakGanoAlaniniGostermez()
    {
        var metin = await UstBilgiAsync(new KapaliOgrenciBilgiKaynagi());

        Assert.DoesNotContain("GANO", metin);
        Assert.DoesNotContain("·", metin);
    }

    [Fact]
    public async Task KaynakDegerVerirseGanoVeKaynakGosterilir()
    {
        var metin = await UstBilgiAsync(new SahteKaynak(GanoSonucu.Deger(3.12m, "ÖBİS", DateTime.UtcNow)));

        Assert.EndsWith("999900001 · GANO 3,12 · ÖBİS", metin);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("4.5")]
    public async Task GecersizDegerGosterilmez(string gano)
    {
        var deger = decimal.Parse(gano, System.Globalization.CultureInfo.InvariantCulture);
        var metin = await UstBilgiAsync(new SahteKaynak(GanoSonucu.Deger(deger, "ÖBİS", DateTime.UtcNow)));

        Assert.DoesNotContain("GANO", metin);
    }
}
