using System.Net;
using System.Reflection;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Areas.Bolum.Controllers;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.MufredatYonetimi;

/// <summary>Sentetik müfredat verisi veren bellek servisi; veritabanına bağlanmaz.</summary>
public sealed class SahteMufredatYonetimiServisi : IMufredatYonetimiServisi
{
    public Task<MufredatListesiViewModel> ListeAsync(CancellationToken iptal = default) =>
        Task.FromResult(MufredatYonetimiGorunumu.Liste(
        [
            new MufredatListeKaydi(1, "Sentetik Geçerli Müfredat", true, 240m, new DateTime(2026, 12, 19, 22, 30, 0, DateTimeKind.Utc), 12, 2),
            new MufredatListeKaydi(2, "Sentetik Eski Müfredat", false, null, new DateTime(2025, 1, 5, 9, 0, 0, DateTimeKind.Utc), 5, 0),
        ]));

    public Task<MufredatYonetimDetayiViewModel?> AyrintiAsync(int id, CancellationToken iptal = default)
    {
        if (id is not (1 or 2)) return Task.FromResult<MufredatYonetimDetayiViewModel?>(null);

        var ders = new Ders
        {
            Id = 1, Kod = "TST101", Ad = "Sentetik Ders", Yariyil = 1, Kredi = 3, Akts = 5, OgretimDiliId = 1,
            Tur = DersTuru.Zorunlu, IcerikDurumu = IcerikDurumu.Alinmadi,
        };
        // 1: geçerli müfredat; 2: geçerli olmayan (etkinleştirilebilir) müfredat.
        var mufredat = new Intibak.Web.Domain.Mufredat
        {
            Id = id, Ad = id == 1 ? "Sentetik Geçerli Müfredat" : "Sentetik Eski Müfredat", Gecerli = id == 1,
            ProgramAkts = id == 1 ? 240m : null,
            OlusturulmaZamani = new DateTime(2026, 12, 19, 22, 30, 0, DateTimeKind.Utc),
            Dersler = [ders],
        };
        return Task.FromResult<MufredatYonetimDetayiViewModel?>(MufredatYonetimiGorunumu.Ayrinti(
            mufredat, new Dictionary<int, string> { [1] = "Türkçe" }, new Dictionary<int, string>(),
            [new YazOkuluKaydi(2026, YazOkuluDurumu.Aciliyor)]));
    }
}

/// <summary>
/// Etkinleştirme servisinin bellek karşılığı; veritabanına bağlanmaz. Çağrıları kaydeder, sonucu testin belirlediği gibi
/// döner. Gerçek servisin iş kuralları (denetim, transaction) <c>MufredatAktiflestirmeKurallari</c> testlerindedir.
/// </summary>
public sealed class SahteMufredatEtkinlestirmeServisi : IMufredatEtkinlestirmeServisi
{
    public List<(int Id, decimal Akts, DenetimAktoru Aktor)> Cagrilar { get; } = [];

    /// <summary>Doluysa ekranda etkinleştirme engeli olarak görünür (rapor tutarsız sayılır).</summary>
    public IReadOnlyList<string> Engeller { get; set; } = [];

    public MufredatEtkinlestirmeDurumu SonrakiDurum { get; set; } = MufredatEtkinlestirmeDurumu.Etkinlestirildi;

    public void Sifirla()
    {
        Cagrilar.Clear();
        Engeller = [];
        SonrakiDurum = MufredatEtkinlestirmeDurumu.Etkinlestirildi;
    }

    public Task<MufredatEtkinlestirmeOnizlemesi> OnizleAsync(int mufredatId, decimal? programAkts, CancellationToken iptal = default) =>
        Task.FromResult(new MufredatEtkinlestirmeOnizlemesi(
            new Intibak.Web.Services.MufredatAktarimi.MufredatDenetimRaporu(
                mufredatId, "Sentetik Eski Müfredat", false, 5, 5, 0, 0, 0, 0, 0, 0,
                Engeller.Count > 0 ? 2 : 0, 0, 0, 0, 0, []),
            Engeller));

    public Task<MufredatEtkinlestirmeSonucu> EtkinlestirAsync(
        int mufredatId, decimal programAkts, DenetimAktoru aktor, CancellationToken iptal = default)
    {
        Cagrilar.Add((mufredatId, programAkts, aktor));
        var basarili = SonrakiDurum == MufredatEtkinlestirmeDurumu.Etkinlestirildi;
        return Task.FromResult(new MufredatEtkinlestirmeSonucu(
            SonrakiDurum, mufredatId, "Sentetik Eski Müfredat", programAkts,
            basarili ? [] : ["Sentetik engel nedeni."], basarili ? [1] : []));
    }
}

/// <summary>Gerçek uygulama (giriş, çerez, politikalar), bellek kimlik deposu ve sentetik müfredat servisleri.</summary>
public sealed class MufredatYonetimiUygulamasi : IDisposable
{
    public BellekKimlikUygulamasi Kimlik { get; } = new();
    public WebApplicationFactory<Program> Fabrika { get; }
    public SahteMufredatEtkinlestirmeServisi Etkinlestirme { get; } = new();

    public MufredatYonetimiUygulamasi()
    {
        Fabrika = Kimlik.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IMufredatYonetimiServisi, SahteMufredatYonetimiServisi>();
            s.AddSingleton<IMufredatEtkinlestirmeServisi>(Etkinlestirme);
        }));
    }

    public async Task<HttpClient> GirisliIstemciAsync(string no, string rol)
    {
        if (!Kimlik.Depo.Var(no)) await Kimlik.HesapOlusturAsync(no, rol);
        var istemci = OturumsuzIstemci();
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    public HttpClient OturumsuzIstemci() => Fabrika.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost"),
    });

    public void Dispose()
    {
        Fabrika.Dispose();
        Kimlik.Dispose();
    }
}

/// <summary>
/// Bölüm paneli müfredat ekranı: üç panel rolü görüntüler; öğrenci ve oturumsuz kullanıcı giremez.
/// Okuma eylemleri GET'tir; tek yazma eylemi (etkinleştirme) için <see cref="ControllerOkumaGetYazmaPostVeAyriPolitikaIster"/>
/// ve <see cref="MufredatEtkinlestirmeErisimTestleri"/> bölüm başkanı dışındakilerin reddedildiğini sınar.
/// </summary>
public class MufredatYonetimiErisimTestleri(MufredatYonetimiUygulamasi uygulama) : IClassFixture<MufredatYonetimiUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private static string Konum(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        var konum = yanit.Headers.Location!;
        return konum.IsAbsoluteUri ? konum.PathAndQuery : konum.OriginalString;
    }

    [Theory]
    [InlineData("41001", Roller.KomisyonUyesi)]
    [InlineData("41002", Roller.KomisyonBaskani)]
    [InlineData("41003", Roller.BolumBaskani)]
    public async Task PanelRolleriMufredatListesiniGorur(string no, string rol)
    {
        var istemci = await uygulama.GirisliIstemciAsync(no, rol);

        var yanit = await istemci.GetAsync("/Bolum/Mufredat", Iptal);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.True(yanit.Headers.CacheControl?.NoStore);
        var html = await MetinAsync(yanit);
        Assert.Contains("Sentetik Geçerli Müfredat", html);
        Assert.Contains("Sentetik Eski Müfredat", html);
        Assert.Contains("20.12.2026", html);
        Assert.Contains("Geçerli değil", html);
    }

    [Theory]
    [InlineData("41011", Roller.KomisyonUyesi)]
    [InlineData("41012", Roller.KomisyonBaskani)]
    [InlineData("41013", Roller.BolumBaskani)]
    public async Task PanelRolleriMufredatAyrintisiniGorur(string no, string rol)
    {
        var istemci = await uygulama.GirisliIstemciAsync(no, rol);

        var yanit = await istemci.GetAsync("/Bolum/Mufredat/Ayrinti/1", Iptal);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var html = await MetinAsync(yanit);
        Assert.Contains("Sentetik Geçerli Müfredat", html);
        Assert.Contains("TST101", html);
        Assert.Contains("Sentetik Ders", html);
        Assert.Contains("2026", html);
    }

    [Fact]
    public async Task OlmayanMufredat404Doner()
    {
        var istemci = await uygulama.GirisliIstemciAsync("41021", Roller.BolumBaskani);

        Assert.Equal(HttpStatusCode.NotFound, (await istemci.GetAsync("/Bolum/Mufredat/Ayrinti/999", Iptal)).StatusCode);
    }

    [Fact]
    public async Task HeadbarMufredatBaglantisiniGosterirVeEtkinIsaretler()
    {
        var istemci = await uygulama.GirisliIstemciAsync("41031", Roller.BolumBaskani);

        var html = await MetinAsync(await istemci.GetAsync("/Bolum/Mufredat", Iptal));

        Assert.Matches("<a[^>]*href=\"/Bolum/Mufredat\"[^>]*aria-current=\"page\"[^>]*>Müfredat</a>|<a[^>]*aria-current=\"page\"[^>]*href=\"/Bolum/Mufredat\"[^>]*>Müfredat</a>", html);
        Assert.DoesNotMatch("aria-current=\"page\"[^>]*>Başvurular</a>", html);
    }

    [Theory]
    [InlineData("/Bolum/Mufredat")]
    [InlineData("/Bolum/Mufredat/Ayrinti/1")]
    public async Task OgrenciGiremez(string adres)
    {
        // Sistem yöneticisi bugün hiçbir alana giriş yapamaz (GirisYonlendirmesi); BolumPaneli politikasından
        // dışlandığı PolitikaMatrisiTestleri'nde sınanır.
        var istemci = await uygulama.GirisliIstemciAsync("100000231", Roller.Ogrenci);

        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync(adres, Iptal)));
    }

    [Theory]
    [InlineData("/Bolum/Mufredat")]
    [InlineData("/Bolum/Mufredat/Ayrinti/1")]
    public async Task OturumsuzKullaniciGiriseYonlendirilir(string adres)
    {
        Assert.StartsWith("/Hesap/Giris", Konum(await uygulama.OturumsuzIstemci().GetAsync(adres, Iptal)));
    }

    // ---- Yapı ----

    [Fact]
    public void ControllerBolumPaneliPolitikasiniIster()
    {
        var oznitelik = typeof(MufredatController).GetCustomAttribute<AuthorizeAttribute>();

        Assert.Equal(Politikalar.BolumPaneli, oznitelik?.Policy);
        Assert.Equal("Bolum", typeof(MufredatController).GetCustomAttribute<AreaAttribute>()?.RouteValue);
    }

    /// <summary>
    /// Okuma eylemleri GET + BolumPaneli; tek yazma eylemi (Etkinlestir) POST + MufredatYonetimi (yalnızca bölüm başkanı).
    /// Yeni bir yazma eylemi eklenirse bu test bilinçli güncellenmeden geçmez.
    /// </summary>
    [Fact]
    public void ControllerOkumaGetYazmaPostVeAyriPolitikaIster()
    {
        var eylemler = typeof(MufredatController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        Assert.NotEmpty(eylemler);
        var yazmalar = eylemler.Where(e => e.GetCustomAttribute<HttpPostAttribute>() is not null).ToList();
        Assert.Equal([nameof(MufredatController.Etkinlestir)], yazmalar.Select(e => e.Name));
        Assert.All(yazmalar, e => Assert.Null(e.GetCustomAttribute<HttpGetAttribute>()));
        Assert.All(yazmalar, e => Assert.Equal(Politikalar.MufredatYonetimi, e.GetCustomAttribute<AuthorizeAttribute>()?.Policy));

        var okumalar = eylemler.Except(yazmalar).ToList();
        Assert.NotEmpty(okumalar);
        Assert.All(okumalar, e => Assert.NotNull(e.GetCustomAttribute<HttpGetAttribute>()));
        Assert.All(okumalar, e => Assert.Equal(Politikalar.BolumPaneli, e.GetCustomAttribute<AuthorizeAttribute>()?.Policy));
    }

    [Fact]
    public void ControllerAntiforgeryDogrulamasiniOtomatikUygular()
    {
        Assert.NotNull(typeof(MufredatController).GetCustomAttribute<AutoValidateAntiforgeryTokenAttribute>());
    }
}
