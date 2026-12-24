using System.Net;
using System.Text.RegularExpressions;
using Intibak.Web.Domain;
using Intibak.Web.Services;

namespace Intibak.Tests.MufredatYonetimi;

/// <summary>
/// Müfredat etkinleştirme POST eylemi: yalnızca bölüm başkanı (MufredatYonetimi), anti-forgery zorunlu, form değeri
/// kültürden bağımsız ayrıştırılır. Servis bellek karşılığıdır (<see cref="SahteMufredatEtkinlestirmeServisi"/>); veritabanı yoktur.
/// </summary>
public class MufredatEtkinlestirmeErisimTestleri(MufredatYonetimiUygulamasi uygulama) : IClassFixture<MufredatYonetimiUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private const string Ayrinti = "/Bolum/Mufredat/Ayrinti/2";
    private const string EtkinlestirAdresi = "/Bolum/Mufredat/Etkinlestir/2";

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private static string Belirtec(string html)
    {
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
        Assert.True(m.Success, "Sayfada anti-forgery belirteci yok.");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    private static Task<HttpResponseMessage> GonderAsync(HttpClient istemci, string belirtec, string? akts, string adres = EtkinlestirAdresi)
    {
        var alanlar = new Dictionary<string, string> { ["__RequestVerificationToken"] = belirtec };
        if (akts is not null) alanlar["programAkts"] = akts;
        return istemci.PostAsync(adres, new FormUrlEncodedContent(alanlar), Iptal);
    }

    private async Task<(HttpClient Istemci, string Belirtec)> BaskanAsync(string no)
    {
        uygulama.Etkinlestirme.Sifirla();
        var istemci = await uygulama.GirisliIstemciAsync(no, Roller.BolumBaskani);
        return (istemci, Belirtec(await MetinAsync(await istemci.GetAsync(Ayrinti, Iptal))));
    }

    // ---- Form görünürlüğü ----

    [Fact]
    public async Task BolumBaskaniGecerliOlmayanMufredattaFormuGorur()
    {
        uygulama.Etkinlestirme.Sifirla();
        var istemci = await uygulama.GirisliIstemciAsync("42001", Roller.BolumBaskani);

        var html = await MetinAsync(await istemci.GetAsync(Ayrinti, Iptal));

        Assert.Contains("name=\"programAkts\"", html);
        Assert.Contains(">Etkinleştir</button>", html);
        Assert.Contains("action=\"/Bolum/Mufredat/Etkinlestir/2\"", html);
        Assert.DoesNotMatch("<button[^>]*disabled", html);
        Assert.DoesNotContain("Etkinleştirilemez", html);
    }

    [Theory]
    [InlineData("42011", Roller.KomisyonUyesi)]
    [InlineData("42012", Roller.KomisyonBaskani)]
    public async Task DigerPanelRolleriFormuGormez(string no, string rol)
    {
        uygulama.Etkinlestirme.Sifirla();
        var istemci = await uygulama.GirisliIstemciAsync(no, rol);

        var yanit = await istemci.GetAsync(Ayrinti, Iptal);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var html = await MetinAsync(yanit);
        Assert.DoesNotContain("programAkts", html);
        Assert.DoesNotContain(">Etkinleştir</button>", html);
    }

    [Fact]
    public async Task GecerliMufredattaFormYoktur()
    {
        uygulama.Etkinlestirme.Sifirla();
        var istemci = await uygulama.GirisliIstemciAsync("42021", Roller.BolumBaskani);

        var html = await MetinAsync(await istemci.GetAsync("/Bolum/Mufredat/Ayrinti/1", Iptal));

        Assert.DoesNotContain("programAkts", html);
    }

    [Fact]
    public async Task KuralGecmeyinceNedenGosterilirVeDugmeKapaliDir()
    {
        uygulama.Etkinlestirme.Sifirla();
        uygulama.Etkinlestirme.Engeller = ["Sentetik denetim engeli."];
        var istemci = await uygulama.GirisliIstemciAsync("42031", Roller.BolumBaskani);

        var html = await MetinAsync(await istemci.GetAsync(Ayrinti, Iptal));

        Assert.Contains("Etkinleştirilemez", html);
        Assert.Contains("Sentetik denetim engeli.", html);
        Assert.Contains("Tekrarlanan ders kodu: 2", html);
        Assert.Matches("<button[^>]*disabled[^>]*>Etkinleştir</button>", html);
    }

    // ---- Yetki ----

    [Theory]
    [InlineData("42041", Roller.KomisyonUyesi)]
    [InlineData("42042", Roller.KomisyonBaskani)]
    [InlineData("100000241", Roller.Ogrenci)]
    public async Task BolumBaskaniDisindakiRollerEtkinlestiremez(string no, string rol)
    {
        uygulama.Etkinlestirme.Sifirla();
        var istemci = await uygulama.GirisliIstemciAsync(no, rol);

        // Yetki denetimi anti-forgery'den önce çalışır: belirteçsiz de olsa yanıt 403'tür, 400 değil.
        using var yanit = await GonderAsync(istemci, "gecersiz", "240");

        Assert.True(
            yanit.StatusCode == HttpStatusCode.Forbidden
            || (yanit.StatusCode == HttpStatusCode.Redirect && yanit.Headers.Location!.OriginalString.Contains("/Hesap/ErisimEngellendi")),
            $"Beklenmeyen yanıt: {(int)yanit.StatusCode} {yanit.Headers.Location}");
        Assert.Empty(uygulama.Etkinlestirme.Cagrilar);
    }

    [Fact]
    public async Task OturumsuzKullaniciEtkinlestiremez()
    {
        uygulama.Etkinlestirme.Sifirla();
        using var yanit = await GonderAsync(uygulama.OturumsuzIstemci(), "gecersiz", "240");

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.StartsWith("/Hesap/Giris", yanit.Headers.Location!.IsAbsoluteUri ? yanit.Headers.Location.PathAndQuery : yanit.Headers.Location.OriginalString);
        Assert.Empty(uygulama.Etkinlestirme.Cagrilar);
    }

    [Fact]
    public async Task BolumBaskaniBelirtecsizPostReddedilir()
    {
        var (istemci, _) = await BaskanAsync("42051");

        using var yanit = await istemci.PostAsync(EtkinlestirAdresi,
            new FormUrlEncodedContent(new Dictionary<string, string> { ["programAkts"] = "240" }), Iptal);

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Empty(uygulama.Etkinlestirme.Cagrilar);
    }

    // ---- Etkinleştirme akışı ----

    [Fact]
    public async Task BolumBaskaniEtkinlestirir_AktorVeDegerServiseGecer()
    {
        var (istemci, belirtec) = await BaskanAsync("42061");

        using var yanit = await GonderAsync(istemci, belirtec, "240,5");

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.EndsWith(Ayrinti, yanit.Headers.Location!.OriginalString);
        var cagri = Assert.Single(uygulama.Etkinlestirme.Cagrilar);
        Assert.Equal(2, cagri.Id);
        Assert.Equal(240.5m, cagri.Akts);
        Assert.False(string.IsNullOrEmpty(cagri.Aktor.Id));
        Assert.Contains(Roller.BolumBaskani, cagri.Aktor.Rol);

        var html = await MetinAsync(await istemci.GetAsync(Ayrinti, Iptal));
        Assert.Contains("müfredatı geçerli olarak etkinleştirildi", html);
        Assert.Contains("program AKTS 240,5", html);
        Assert.Contains("Önceki geçerli müfredat geçerli değil durumuna alındı.", html);
    }

    [Theory]
    [InlineData("240.5", 240.5)]   // tr-TR model bağlayıcısı bunu 2405 okurdu
    [InlineData("240", 240)]
    [InlineData(" 120,25 ", 120.25)]
    public async Task AktsMetniKulturdenBagimsizOkunur(string girdi, double beklenen)
    {
        var (istemci, belirtec) = await BaskanAsync("42071");

        using var yanit = await GonderAsync(istemci, belirtec, girdi);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.Equal((decimal)beklenen, Assert.Single(uygulama.Etkinlestirme.Cagrilar).Akts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("1e2")]
    [InlineData("1.000,5")]
    public async Task GecersizAktsServiseGitmezVeHataGosterilir(string? girdi)
    {
        var (istemci, belirtec) = await BaskanAsync("42081");

        using var yanit = await GonderAsync(istemci, belirtec, girdi);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.Empty(uygulama.Etkinlestirme.Cagrilar);
        var html = await MetinAsync(await istemci.GetAsync(Ayrinti, Iptal));
        Assert.Contains("Program AKTS değeri sayı olarak girilmelidir", html);
    }

    [Theory]
    [InlineData(MufredatEtkinlestirmeDurumu.KurallarGecmedi)]
    [InlineData(MufredatEtkinlestirmeDurumu.DenetimSirasindaDegisti)]
    public async Task ServisReddedinceHataGosterilirVeGirilenDegerKorunur(MufredatEtkinlestirmeDurumu durum)
    {
        var (istemci, belirtec) = await BaskanAsync("42091");
        uygulama.Etkinlestirme.SonrakiDurum = durum;

        using var yanit = await GonderAsync(istemci, belirtec, "240");

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        var html = await MetinAsync(await istemci.GetAsync(Ayrinti, Iptal));
        Assert.Contains("hiçbir değişiklik yapılmadı", html);
        Assert.Contains("Sentetik engel nedeni.", html);
        Assert.DoesNotContain("etkinleştirildi", html);
        Assert.Matches("name=\"programAkts\"[^>]*value=\"240\"|value=\"240\"[^>]*name=\"programAkts\"", html);
    }

    [Fact]
    public async Task OlmayanMufredatiEtkinlestirmek404Doner()
    {
        var (istemci, belirtec) = await BaskanAsync("42101");
        uygulama.Etkinlestirme.SonrakiDurum = MufredatEtkinlestirmeDurumu.Bulunamadi;

        using var yanit = await GonderAsync(istemci, belirtec, "240", "/Bolum/Mufredat/Etkinlestir/999");

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
    }
}
