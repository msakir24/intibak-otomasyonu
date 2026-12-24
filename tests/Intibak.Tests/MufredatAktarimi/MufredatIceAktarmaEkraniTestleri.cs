using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.RegularExpressions;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Areas.Bolum.Controllers;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.MufredatAktarimi;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using S = Intibak.Web.Services.MufredatAktarimi.MufredatSablonu;

namespace Intibak.Tests.MufredatAktarimi;

/// <summary>Kaydedicinin bellek karşılığı: gerçek doğrulama katmanını çalıştırır, "kaydedilen" müfredatı listede tutar.</summary>
public sealed class SahteMufredatKaydedici : IMufredatKaydedici
{
    public List<AktarilacakMufredat> Kaydedilenler { get; } = [];
    public DenetimAktoru? SonKayitAktoru { get; private set; }
    public MufredatReferanslari Referanslar { get; set; } = SentetikExcel.Referanslar;

    public void Sifirla()
    {
        Kaydedilenler.Clear();
        SonKayitAktoru = null;
        Referanslar = SentetikExcel.Referanslar;
    }

    public Task<MufredatReferanslari> ReferanslarAsync(CancellationToken iptal = default) => Task.FromResult(Referanslar);

    public Task<KayitSonucu> AktarAsync(AktarimDosyasi dosya, bool deneme, CancellationToken iptal = default, DenetimAktoru? aktor = null)
    {
        var bildirimler = new AktarimBildirimleri();
        var mufredat = MufredatKaydedici.Dogrula(dosya, Referanslar, bildirimler);
        if (mufredat is null) return Task.FromResult(new KayitSonucu(KayitDurumu.DogrulamaHatasi, bildirimler));
        if (Kaydedilenler.Any(k => TurkceKarsilastirma.Esit(k.Ad, mufredat.Ad)))
            return Task.FromResult(new KayitSonucu(KayitDurumu.ZatenVar, bildirimler, Mufredat: mufredat));
        if (deneme) return Task.FromResult(new KayitSonucu(KayitDurumu.Denendi, bildirimler, Mufredat: mufredat));

        Kaydedilenler.Add(mufredat);
        SonKayitAktoru = aktor;
        return Task.FromResult(new KayitSonucu(KayitDurumu.Kaydedildi, bildirimler, 77, mufredat));
    }
}

public sealed class MufredatIceAktarmaUygulamasi : IDisposable
{
    public BellekKimlikUygulamasi Kimlik { get; } = new();
    public SahteMufredatKaydedici Kaydedici { get; } = new();
    public WebApplicationFactory<Program> Fabrika { get; }

    public MufredatIceAktarmaUygulamasi() =>
        Fabrika = Kimlik.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IMufredatKaydedici>(Kaydedici)));

    public HttpClient OturumsuzIstemci() => Fabrika.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost"),
    });

    public async Task<HttpClient> GirisliIstemciAsync(string no, string rol)
    {
        if (!Kimlik.Depo.Var(no)) await Kimlik.HesapOlusturAsync(no, rol);
        var istemci = OturumsuzIstemci();
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    public void Dispose()
    {
        Fabrika.Dispose();
        Kimlik.Dispose();
    }
}

/// <summary>
/// İçe aktarma ekranı uçtan uca: gerçek giriş, politika, anti-forgery, .xlsx okuyucu, doğrulama ve önizleme deposu; yalnızca
/// veritabanı kısmı bellektedir (SQL Server'a bağlanmaz).
/// </summary>
public class MufredatIceAktarmaEkraniTestleri(MufredatIceAktarmaUygulamasi uygulama) : IClassFixture<MufredatIceAktarmaUygulamasi>
{
    private const string Adres = "/Bolum/MufredatAktarimi";
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private static string GizliAlan(string html, string ad)
    {
        var m = Regex.Match(html, $"<input[^>]*name=\"{ad}\"[^>]*value=\"([^\"]+)\"");
        Assert.True(m.Success, $"Sayfada {ad} alanı yok.");
        return m.Groups[1].Value;
    }

    private static string Konum(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        var konum = yanit.Headers.Location!;
        return konum.IsAbsoluteUri ? konum.PathAndQuery : konum.OriginalString;
    }

    private async Task<(HttpClient Istemci, string Csrf)> BaskanAsync(string no)
    {
        uygulama.Kaydedici.Sifirla();
        var istemci = await uygulama.GirisliIstemciAsync(no, Roller.BolumBaskani);
        return (istemci, GizliAlan(await MetinAsync(await istemci.GetAsync(Adres, Iptal)), "__RequestVerificationToken"));
    }

    private static Task<HttpResponseMessage> YukleAsync(HttpClient istemci, string? csrf, byte[]? icerik, string ad = "sentetik.xlsx")
    {
        var form = new MultipartFormDataContent();
        if (csrf is not null) form.Add(new StringContent(csrf), "__RequestVerificationToken");
        if (icerik is not null)
        {
            var dosya = new ByteArrayContent(icerik);
            dosya.Headers.ContentType = new MediaTypeHeaderValue(ExcelOkuyucu.IcerikTuru);
            form.Add(dosya, "dosya", ad);
        }
        return istemci.PostAsync(Adres + "/Onizle", form, Iptal);
    }

    private static Task<HttpResponseMessage> KaydetAsync(HttpClient istemci, string csrf, string belirtec, bool onay = true)
    {
        var alanlar = new Dictionary<string, string> { ["__RequestVerificationToken"] = csrf, ["belirtec"] = belirtec };
        if (onay) alanlar["onay"] = "true";
        return istemci.PostAsync(Adres + "/Kaydet", new FormUrlEncodedContent(alanlar), Iptal);
    }

    // ---- Yetki ----

    [Theory]
    [InlineData("43001", Roller.KomisyonUyesi)]
    [InlineData("43002", Roller.KomisyonBaskani)]
    [InlineData("100000431", Roller.Ogrenci)]
    public async Task BolumBaskaniDisindakiRollerErisemez(string no, string rol)
    {
        uygulama.Kaydedici.Sifirla();
        var istemci = await uygulama.GirisliIstemciAsync(no, rol);

        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync(Adres, Iptal)));
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync(Adres + "/Sablon", Iptal)));
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await YukleAsync(istemci, null, SentetikExcel.Gecerli())));
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await KaydetAsync(istemci, "x", "x")));
        Assert.Empty(uygulama.Kaydedici.Kaydedilenler);
    }

    [Fact]
    public async Task OturumsuzKullaniciGiriseYonlendirilir() =>
        Assert.StartsWith("/Hesap/Giris", Konum(await uygulama.OturumsuzIstemci().GetAsync(Adres, Iptal)));

    [Fact]
    public async Task BelirtecsizPostReddedilir()
    {
        var (istemci, _) = await BaskanAsync("43011");

        Assert.Equal(HttpStatusCode.BadRequest, (await YukleAsync(istemci, null, SentetikExcel.Gecerli())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await KaydetAsync(istemci, "gecersiz", "x")).StatusCode);
    }

    [Fact]
    public void ButunEylemlerMufredatYonetimiIster()
    {
        var eylemler = typeof(MufredatAktarimiController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        Assert.All(eylemler, e => Assert.Equal(Politikalar.MufredatYonetimi, e.GetCustomAttribute<AuthorizeAttribute>()?.Policy));
        Assert.Equal(["Kaydet", "Onizle"], eylemler.Where(e => e.GetCustomAttribute<HttpPostAttribute>() is not null).Select(e => e.Name).Order());
        Assert.NotNull(typeof(MufredatAktarimiController).GetCustomAttribute<AutoValidateAntiforgeryTokenAttribute>());
    }

    // ---- Şablon ----

    [Fact]
    public async Task SablonIndirilirVeOkunabilir()
    {
        var (istemci, _) = await BaskanAsync("43021");

        var yanit = await istemci.GetAsync(Adres + "/Sablon", Iptal);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Equal(MufredatSablonuExcel.DosyaAdi, yanit.Content.Headers.ContentDisposition?.FileName);
        Assert.NotNull(ExcelOkuyucu.Oku(await yanit.Content.ReadAsByteArrayAsync(Iptal)).Dosya);
    }

    // ---- Önizleme ve onay ----

    [Fact]
    public async Task HatasizDosyaOnceOzetlenirSonraOnaylaBirKezKaydedilir()
    {
        var (istemci, csrf) = await BaskanAsync("43031");

        var onizleme = await YukleAsync(istemci, csrf, SentetikExcel.Gecerli());
        var html = await MetinAsync(onizleme);

        Assert.Equal(HttpStatusCode.OK, onizleme.StatusCode);
        Assert.Contains("TEST MÜFREDATI (sentetik)", html);
        Assert.Contains("TST301", html);
        Assert.Contains("henüz kaydedilmedi", html);
        Assert.Empty(uygulama.Kaydedici.Kaydedilenler);

        var belirtec = GizliAlan(html, "belirtec");
        Assert.EndsWith("/Bolum/Mufredat/Ayrinti/77", Konum(await KaydetAsync(istemci, csrf, belirtec)));
        Assert.Equal("TEST MÜFREDATI (sentetik)", Assert.Single(uygulama.Kaydedici.Kaydedilenler).Ad);
        Assert.Equal("43031", uygulama.Kaydedici.SonKayitAktoru?.Ad);
        Assert.Contains(uygulama.Kimlik.Gunlukler.Iletiler, i => i.StartsWith("Müfredat içe aktarıldı: müfredat 77, 2 ders", StringComparison.Ordinal));

        // Belirteç bir kez kullanılır: aynı form yeniden gönderilirse ikinci kayıt oluşmaz.
        Assert.Contains("daha önce kullanılmış", await MetinAsync(await KaydetAsync(istemci, csrf, belirtec)));
        Assert.Single(uygulama.Kaydedici.Kaydedilenler);
    }

    [Fact]
    public async Task OnayKutusuIsaretlenmedenKaydedilmezVeOnizlemeKorunur()
    {
        var (istemci, csrf) = await BaskanAsync("43032");
        var belirtec = GizliAlan(await MetinAsync(await YukleAsync(istemci, csrf, SentetikExcel.Gecerli())), "belirtec");

        var html = await MetinAsync(await KaydetAsync(istemci, csrf, belirtec, onay: false));

        Assert.Contains("onay kutusunu işaretleyin", html);
        Assert.Equal(belirtec, GizliAlan(html, "belirtec"));
        Assert.Empty(uygulama.Kaydedici.Kaydedilenler);
    }

    [Fact]
    public async Task BaskaKullanicininOnizlemesiKaydedilemez()
    {
        var (sahibi, csrf) = await BaskanAsync("43033");
        var belirtec = GizliAlan(await MetinAsync(await YukleAsync(sahibi, csrf, SentetikExcel.Gecerli())), "belirtec");
        var (baskasi, baskaCsrf) = await BaskanAsync("43034");

        var html = await MetinAsync(await KaydetAsync(baskasi, baskaCsrf, belirtec));

        Assert.Contains("süresi dolmuş", html);
        Assert.Empty(uygulama.Kaydedici.Kaydedilenler);
    }

    [Fact]
    public async Task HatalarSayfaSatirVeSutunlaRaporlanirVeOnayFormuCikmaz()
    {
        var (istemci, csrf) = await BaskanAsync("43035");
        var icerik = SentetikExcel.Gecerli(k =>
        {
            k.Worksheet(S.Dersler.Ad).Cell(2, 4).Value = 3.456;
            k.Worksheet(S.Dersler.Ad).Cell(3, 7).Value = "<script>x</script>";
        });

        var yanit = await YukleAsync(istemci, csrf, icerik);
        var ham = await yanit.Content.ReadAsStringAsync(Iptal);
        var html = WebUtility.HtmlDecode(ham);

        Assert.Contains("Dosyada 2 hata var", html);
        Assert.Matches(@"<td>Dersler</td>\s*<td class=""sayi sag"">2</td>\s*<td>Kredi</td>\s*<td class=""mfy-mesaj"">En fazla 2 ondalık basamak", html);
        Assert.Matches(@"<td class=""sayi sag"">3</td>\s*<td>Ders türü</td>", html);
        Assert.DoesNotContain("<script>x", ham);
        Assert.DoesNotContain("Müfredatı kaydet", html);
    }

    [Fact]
    public async Task AyniAdliMufredatOnizlemedeBildirilir()
    {
        var (istemci, csrf) = await BaskanAsync("43036");
        await KaydetAsync(istemci, csrf, GizliAlan(await MetinAsync(await YukleAsync(istemci, csrf, SentetikExcel.Gecerli())), "belirtec"));

        var html = await MetinAsync(await YukleAsync(istemci, csrf, SentetikExcel.Gecerli()));

        Assert.Contains("bu adla bir müfredat var", html);
        Assert.DoesNotContain("Müfredatı kaydet", html);
    }

    [Fact]
    public async Task OnaydaDosyaYenidenDogrulanir()
    {
        var (istemci, csrf) = await BaskanAsync("43037");
        var belirtec = GizliAlan(await MetinAsync(await YukleAsync(istemci, csrf, SentetikExcel.Gecerli())), "belirtec");
        uygulama.Kaydedici.Referanslar = new MufredatReferanslari([new("Türkçe", 1)], SentetikExcel.Referanslar.HavuzTurleri);

        var html = await MetinAsync(await KaydetAsync(istemci, csrf, belirtec));

        Assert.Contains("yeniden doğrulanamadı", html);
        Assert.Contains("'İngilizce' geçerli bir değer değil", html);
        Assert.Empty(uygulama.Kaydedici.Kaydedilenler);
    }

    // ---- Dosya denetimleri ----

    [Fact]
    public async Task GecersizDosyalarAnlasilirIletiVerir()
    {
        var (istemci, csrf) = await BaskanAsync("43041");

        Assert.Contains("dosyasını seçin", await MetinAsync(await YukleAsync(istemci, csrf, null)));
        Assert.Contains(".xlsx uzantılı", await MetinAsync(await YukleAsync(istemci, csrf, SentetikExcel.Gecerli(), "a.xlsm")));
        Assert.Contains("geçerli bir Excel", await MetinAsync(await YukleAsync(istemci, csrf, "metin"u8.ToArray())));
        Assert.Contains("en fazla 5 MB", await MetinAsync(await YukleAsync(istemci, csrf, new byte[ExcelOkuyucu.EnBuyukBoyut + 1])));
    }

    // ---- Önizleme deposu ----

    private sealed class ElleSaat : TimeProvider
    {
        public DateTimeOffset Simdi { get; set; } = new(2026, 12, 22, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Simdi;
    }

    [Fact]
    public void OnizlemeSuresiDoluncaKullanilamaz()
    {
        var saat = new ElleSaat();
        var depo = new MufredatOnizlemeDeposu(saat);
        var onizleme = new MufredatOnizlemesi("b1", "a.xlsx", "", new AktarimDosyasi([]), new AktarilacakMufredat("A", null, [], [], [], [], []), []);
        depo.Sakla("k1", onizleme);

        Assert.Same(onizleme, depo.Bul("k1", "b1"));
        Assert.Null(depo.Bul("k1", "yanlis"));
        Assert.Null(depo.Bul("k2", "b1"));

        saat.Simdi += MufredatOnizlemeDeposu.Sure;
        Assert.Null(depo.Al("k1", "b1"));
    }
}
