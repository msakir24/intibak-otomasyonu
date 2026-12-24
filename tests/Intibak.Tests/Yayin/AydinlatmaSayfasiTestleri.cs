using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Intibak.Tests.Yayin;

/// <summary>Aydınlatma (KVKK) taslak sayfası (AŞ8): anonim erişilebilir ve taslak olduğu açıkça işaretli. Veritabanına gitmez.</summary>
public class AydinlatmaSayfasiTestleri(Yetkilendirme.TestUygulamasi uygulama) : IClassFixture<Yetkilendirme.TestUygulamasi>
{
    private HttpClient Istemci() => uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task SayfaOturumsuzAcilirVeTaslakOlduguAcikcaYazar()
    {
        using var yanit = await Istemci().GetAsync("/Kurumsal/Aydinlatma", TestContext.Current.CancellationToken);
        var html = System.Net.WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Contains("TASLAK — kurum hukuk birimi onayı bekliyor", html);
        Assert.Contains("lang=\"tr\"", html);
        Assert.Contains("<h1", html);
        Assert.Contains("css/pages/kurumsal.css", html);
        // Satır içi betik yok (CSP); yalnızca kendi sunucumuzdan yüklenen betikler.
        Assert.DoesNotContain("<script>", html);
    }

    [Fact]
    public async Task SayfaTumKonuBasliklariniVeKurumaAitAlanlariIcerirAmaHukukiMetinUydurmaz()
    {
        var html = System.Net.WebUtility.HtmlDecode(
            await Istemci().GetStringAsync("/Kurumsal/Aydinlatma", TestContext.Current.CancellationToken));

        foreach (var baslik in new[] { "Veri sorumlusu", "İşlenen kişisel veri kategorileri", "İşleme amaçları",
                     "Toplama yöntemi ve hukuki sebep", "Kişisel verilerin aktarılması", "Saklama ve imha süresi",
                     "İlgili kişinin hakları ve başvuru yolu" })
            Assert.Contains(baslik, html);

        // Her konu başlığının gövdesi kurum tarafından doldurulacak yer tutucudur.
        Assert.True(System.Text.RegularExpressions.Regex.Matches(html, "\\[Kurum tarafından doldurulacak").Count >= 7);
    }

    [Fact]
    public async Task SayfaGuvenlikBasliklariniAlir()
    {
        using var yanit = await Istemci().GetAsync("/Kurumsal/Aydinlatma", TestContext.Current.CancellationToken);

        Assert.True(yanit.Headers.Contains("Content-Security-Policy"));
        Assert.Equal("nosniff", yanit.Headers.GetValues("X-Content-Type-Options").Single());
    }
}
