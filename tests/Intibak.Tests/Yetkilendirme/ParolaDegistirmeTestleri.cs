using System.Net;
using System.Text.RegularExpressions;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;

namespace Intibak.Tests.Yetkilendirme;

// Personelin kendi parolasını değiştirmesi: gerçek giriş, çerez, anti-forgery ve politikalarla uçtan uca; kullanıcılar ve
// denetim kaydı bellekte, parolalar sentetiktir. Giriş hız sınırı nedeniyle bu sınıf kendi uygulamasını kullanır.
public sealed partial class ParolaDegistirmeTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private const string Adres = "/Parola/Degistir";
    private const string YeniParola = "Sentetik-Yeni-Parola-2027!";

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex BelirtecDeseni();

    private async Task<HttpClient> GirisliAsync(string no, string rol)
    {
        if (!uygulama.Depo.Var(no)) await uygulama.HesapOlusturAsync(no, rol);
        var istemci = uygulama.CerezliIstemci();
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    private static async Task<HttpResponseMessage> DegistirAsync(HttpClient istemci, string mevcut, string yeni, string? tekrar = null)
    {
        var html = await istemci.GetStringAsync(Adres, Iptal);
        return await istemci.PostAsync(Adres, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["MevcutParola"] = mevcut,
            ["YeniParola"] = yeni,
            ["YeniParolaTekrar"] = tekrar ?? yeni,
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(BelirtecDeseni().Match(html).Groups[1].Value),
        }), Iptal);
    }

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private async Task<HttpStatusCode> GirisKoduAsync(string no, string parola) =>
        (await BellekKimlikUygulamasi.GirisYapAsync(uygulama.CerezliIstemci(), no, parola)).StatusCode;

    private int ParolaKaydiSayisi() => uygulama.Denetim.Girdiler.Count(g => g.Tur == IslemTuru.ParolaYenilendi);

    [Theory]
    [InlineData("61001", Roller.KomisyonUyesi, "/Bolum/Profilim")] // bölüm panelinde menü Profilim'e, o da parolaya götürür
    [InlineData("61002", Roller.SistemYoneticisi, "/Yonetim/PersonelHesaplari")]
    public async Task PersonelSayfayiKendiPanelindeAcar_UstMenudeBaglantiVardir(string no, string rol, string panel)
    {
        var istemci = await GirisliAsync(no, rol);

        var sayfa = await istemci.GetStringAsync(Adres, Iptal);
        var panelSayfasi = await istemci.GetStringAsync(panel, Iptal);

        Assert.Contains("name=\"MevcutParola\"", sayfa);
        Assert.Contains("name=\"__RequestVerificationToken\"", sayfa);
        Assert.Contains(panel == "/Bolum/Profilim" ? $"href=\"{panel}\"" : $"href=\"{Adres}\"", sayfa);
        Assert.Contains($"href=\"{Adres}\"", panelSayfasi);
    }

    [Fact]
    public async Task OturumsuzGirisSayfasinaGider_OgrenciErisemez_BelirtecsizIstekReddedilir()
    {
        var oturumsuz = await uygulama.CerezliIstemci().GetAsync(Adres, Iptal);
        Assert.StartsWith("/Hesap/Giris", oturumsuz.Headers.Location!.PathAndQuery);

        var ogrenci = await GirisliAsync("100000910", Roller.Ogrenci);
        Assert.StartsWith("/Hesap/ErisimEngellendi", (await ogrenci.GetAsync(Adres, Iptal)).Headers.Location!.PathAndQuery);

        var personel = await GirisliAsync("61010", Roller.BolumBaskani);
        var belirtecsiz = await personel.PostAsync(Adres, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["MevcutParola"] = BellekKimlikUygulamasi.TestParolasi,
            ["YeniParola"] = YeniParola,
            ["YeniParolaTekrar"] = YeniParola,
        }), Iptal);
        Assert.Equal(HttpStatusCode.BadRequest, belirtecsiz.StatusCode);
    }

    [Fact]
    public async Task HataliGirdiParolayiDegistirmez_ParolaEkranaYazilmaz()
    {
        var istemci = await GirisliAsync("61020", Roller.KomisyonBaskani);
        var onceki = ParolaKaydiSayisi();

        foreach (var (mevcut, yeni, tekrar, ileti) in new[]
                 {
                     ("Yanlis-Parola-123!", YeniParola, YeniParola, "Mevcut parola hatalı."),
                     (BellekKimlikUygulamasi.TestParolasi, YeniParola, YeniParola + "x", "Parolalar birbirinden farklı."),
                     (BellekKimlikUygulamasi.TestParolasi, "kisaparola", "kisaparola", "Parola en az"),
                     (BellekKimlikUygulamasi.TestParolasi, BellekKimlikUygulamasi.TestParolasi, BellekKimlikUygulamasi.TestParolasi,
                         "mevcut paroladan farklı"),
                 })
        {
            var yanit = await DegistirAsync(istemci, mevcut, yeni, tekrar);
            var html = await MetinAsync(yanit);

            Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
            Assert.Contains(ileti, html);
            Assert.DoesNotContain(YeniParola, html);
            Assert.DoesNotContain(BellekKimlikUygulamasi.TestParolasi, html);
        }

        Assert.Equal(onceki, ParolaKaydiSayisi());
        Assert.Equal(HttpStatusCode.Redirect, await GirisKoduAsync("61020", BellekKimlikUygulamasi.TestParolasi));
    }

    [Fact]
    public async Task BasariliDegisiklik_OturumuTazeler_DenetimeParolasizYazilir()
    {
        var istemci = await GirisliAsync("61030", Roller.KomisyonUyesi);
        var onceki = ParolaKaydiSayisi();

        var yanit = await DegistirAsync(istemci, BellekKimlikUygulamasi.TestParolasi, YeniParola);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.Contains(yanit.Headers.GetValues("Set-Cookie"), c => c.StartsWith("Intibak.Oturum="));
        Assert.Contains("Parolanız değiştirildi.", WebUtility.HtmlDecode(await istemci.GetStringAsync(Adres, Iptal)));
        Assert.Equal(onceki + 1, ParolaKaydiSayisi());
        var kayit = uygulama.Denetim.Girdiler.Last(g => g.Tur == IslemTuru.ParolaYenilendi);
        Assert.Equal(uygulama.Depo.KimlikBul("61030"), kayit.Aktor.Id);
        Assert.DoesNotContain(YeniParola, kayit.AyrintiJson);
        Assert.Equal(HttpStatusCode.OK, await GirisKoduAsync("61030", BellekKimlikUygulamasi.TestParolasi)); // eski parola: giriş formu
        Assert.Equal(HttpStatusCode.Redirect, await GirisKoduAsync("61030", YeniParola));
    }

    [Fact]
    public async Task BesHataliMevcutParolaHesabiKilitler_DogruParolaDaKabulEdilmez()
    {
        var istemci = await GirisliAsync("61040", Roller.KomisyonUyesi);
        for (var i = 0; i < 5; i++) await DegistirAsync(istemci, "Yanlis-Parola-123!", YeniParola);

        var yanit = await DegistirAsync(istemci, BellekKimlikUygulamasi.TestParolasi, YeniParola);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        Assert.Contains("15 dakika sonra", await MetinAsync(yanit));
    }
}

// Hız sınırı kendi uygulamasında: dakikada 15 isteğin üstü, parola denetimine hiç ulaşmadan 429 alır.
public sealed class ParolaDegistirmeHizSiniriTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    [Fact]
    public async Task OnBesIstektenSonraReddedilir()
    {
        var istemci = uygulama.CerezliIstemci();
        async Task<HttpStatusCode> GonderAsync() => (await istemci.PostAsync("/Parola/Degistir",
            new FormUrlEncodedContent(new Dictionary<string, string>()), TestContext.Current.CancellationToken)).StatusCode;

        for (var i = 0; i < 15; i++) Assert.NotEqual(HttpStatusCode.TooManyRequests, await GonderAsync());

        Assert.Equal(HttpStatusCode.TooManyRequests, await GonderAsync());
    }
}
