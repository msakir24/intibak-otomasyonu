using System.Net;
using System.Text.RegularExpressions;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Areas.Bolum.Controllers;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.YapayZeka;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.YapayZeka;

// İçerik karşılaştırma sayfası uçtan uca: gerçek giriş, politikalar, kayda dayalı yetki ve anti-forgery; veri bellekte,
// gömücü sahtedir.
public class IcerikKarsilastirmaErisimTestleri : IClassFixture<BellekKimlikUygulamasi>
{
    private const string Sayfa = "/Bolum/IcerikKarsilastirma/Index/1";
    private const string TaslakSayfa = "/Bolum/IcerikKarsilastirma/Index/2";
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    private readonly BellekKimlikUygulamasi _uygulama;

    public IcerikKarsilastirmaErisimTestleri(BellekKimlikUygulamasi uygulama)
    {
        _uygulama = uygulama;
        var mufredat = new Web.Domain.Mufredat { Id = 1, Ad = "Sentetik Müfredat" };
        mufredat.Dersler.Add(Ders(101, "SNT201", "Sentetik Programlama", "diziler, döngüler, fonksiyonlar"));
        mufredat.Dersler.Add(Ders(102, "SNT202", "Sentetik Tarih", "tarih, coğrafya"));
        mufredat.Dersler.Add(Ders(103, "SNT203", "Sentetik İçeriksiz", null));
        mufredat.Dersler.Add(Ders(104, "SNT204", "Sentetik Konusuz", "Haftalık içerik\n1. hafta: -\n2. hafta: Ara sınav"));
        uygulama.Panel.Basvurular.Single(b => b.Id == 1).Mufredat = mufredat;
    }

    private static Ders Ders(int id, string kod, string ad, string? icerik) => new()
    {
        Id = id, Kod = kod, Ad = ad, Icerik = icerik, Tur = DersTuru.Zorunlu, Yariyil = 1,
    };

    private WebApplicationFactory<Program> Uygulama(IMetinGomucu gomucu) => _uygulama.WithWebHostBuilder(b =>
        b.ConfigureTestServices(s => s.AddSingleton(gomucu)));

    private async Task<HttpClient> GirisAsync(WebApplicationFactory<Program> uygulama, string no, string rol)
    {
        if (!_uygulama.Depo.Var(no)) await _uygulama.HesapOlusturAsync(no, rol);
        var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private static string Belirtec(string html) => WebUtility.HtmlDecode(
        Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value);

    private static async Task<HttpResponseMessage> GonderAsync(HttpClient istemci, string metin, string adres = Sayfa,
        params (string Ad, string Deger)[] ek)
    {
        // Belirteç, kullanıcının erişebildiği karşılaştırma sayfasından alınır.
        var html = await istemci.GetStringAsync(Sayfa, Iptal);
        var alanlar = new Dictionary<string, string> { ["metin"] = metin, ["__RequestVerificationToken"] = Belirtec(html) };
        foreach (var (ad, deger) in ek) alanlar[ad] = deger;
        return await istemci.PostAsync(adres, new FormUrlEncodedContent(alanlar), Iptal);
    }

    private static string AnaIcerik(string html) => html[html.IndexOf("<main", StringComparison.Ordinal)..html.IndexOf("</main>", StringComparison.Ordinal)];

    [Theory]
    [InlineData("41001", Roller.KomisyonUyesi)]
    [InlineData("41002", Roller.KomisyonBaskani)]
    public async Task KomisyonKarsilastirir_SiraVeKonularGosterilir_PuanVeHukumYok(string no, string rol)
    {
        using var istemci = await GirisAsync(Uygulama(new SahteMetinGomucu()), no, rol);

        var bos = await MetinAsync(await istemci.GetAsync(Sayfa, Iptal));
        Assert.Contains("Öneri; eşdeğerlik kararı komisyonundur.", bos);
        Assert.Contains("SNT201 — Sentetik Programlama", bos);
        Assert.DoesNotContain("SNT203", bos); // içeriği olmayan ders listeye girmez
        Assert.DoesNotContain("SNT204", bos); // konusu olmayan içerik de girmez

        using var yanit = await GonderAsync(istemci, "döngüler, diziler, gizli-ozgun-ifade-7391");

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.True(yanit.Headers.CacheControl?.NoStore);
        var html = AnaIcerik(await MetinAsync(yanit));
        Assert.Contains("AI görüşü: en yakın bölüm dersleri", html);
        Assert.Contains("Metindeki en yakın konu", html);
        Assert.Contains("<td>döngüler</td>", html);
        var siralama = html[html.IndexOf("<ol", StringComparison.Ordinal)..html.IndexOf("</ol>", StringComparison.Ordinal)];
        Assert.InRange(siralama.IndexOf("SNT201", StringComparison.Ordinal), 0, siralama.IndexOf("SNT202", StringComparison.Ordinal));
        Assert.DoesNotContain("%", html);
        // "Karşılanıyor / eksik" hükmü verilmez.
        Assert.DoesNotContain(">Karşılanıyor<", html);
        Assert.DoesNotContain(">Eksik<", html);
        Assert.DoesNotContain(_uygulama.Gunlukler.Iletiler, i => i.Contains("gizli-ozgun-ifade-7391"));
        // Yalnızca giriş kayıtları vardır; karşılaştırma denetim kaydı da yazmaz.
        Assert.All(_uygulama.Denetim.Girdiler, g => Assert.Equal(IslemTuru.GirisBasarili, g.Tur));
    }

    [Fact]
    public async Task SiralamaDugmesiAcilirListedenOnceGelir()
    {
        using var istemci = await GirisAsync(Uygulama(new SahteMetinGomucu()), "41003", Roller.KomisyonUyesi);

        using var yanit = await GonderAsync(istemci, "diziler", ek: [("secilenDersId", "101"), ("onerilenDersId", "102")]);

        var html = await MetinAsync(yanit);
        Assert.Contains("SNT202 — Sentetik Tarih</h3>", html);
        Assert.Contains("<td>coğrafya</td>", html);
    }

    [Fact]
    public async Task ModelYoksaSayfaAcilirVeHesaplanamadigiYazar()
    {
        // Gerçek gömücü, olmayan model klasörü: uygulama açılır ve çalışır.
        using var uygulama = _uygulama.WithWebHostBuilder(b => b.UseSetting(OnnxMetinGomucu.KlasorAnahtari, "Z:\\olmayan-klasor"));
        using var istemci = await GirisAsync(uygulama, "41004", Roller.KomisyonUyesi);

        using var yanit = await GonderAsync(istemci, "diziler");

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var html = await MetinAsync(yanit);
        Assert.Contains("Karşılaştırma şu anda hesaplanamıyor.", html);
        Assert.Contains(">diziler</textarea>", html);
    }

    [Theory]
    [InlineData("", "Karşı dersin içerik metnini yapıştırın.")]
    [InlineData("123 456", "Karşı dersin içerik metnini yapıştırın.")]
    [InlineData(null, "Metin en fazla 20000 karakter olabilir.")]
    public async Task GecersizMetinModeleGonderilmez(string? metin, string hata)
    {
        var gomucu = new SahteMetinGomucu();
        using var istemci = await GirisAsync(Uygulama(gomucu), "41005", Roller.KomisyonUyesi);

        using var yanit = await GonderAsync(istemci, metin ?? new string('a', IcerikKarsilastirmaServisi.EnFazlaMetinUzunlugu + 1));

        Assert.Contains(hata, await MetinAsync(yanit));
        Assert.Equal(0, gomucu.ToplamCagri);
    }

    [Fact]
    public async Task AntiForgeryBelirteciOlmayanPostReddedilir()
    {
        var gomucu = new SahteMetinGomucu();
        using var istemci = await GirisAsync(Uygulama(gomucu), "41006", Roller.KomisyonUyesi);

        using var yanit = await istemci.PostAsync(Sayfa,
            new FormUrlEncodedContent(new Dictionary<string, string> { ["metin"] = "diziler" }), Iptal);

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Equal(0, gomucu.ToplamCagri);
    }

    [Fact]
    public async Task BolumBaskaniSayfayiGorurAmaKarsilastiramaz()
    {
        var gomucu = new SahteMetinGomucu();
        using var istemci = await GirisAsync(Uygulama(gomucu), "41007", Roller.BolumBaskani);

        var html = await MetinAsync(await istemci.GetAsync(Sayfa, Iptal));
        Assert.Contains("Karşılaştırmayı komisyon üyeleri yapabilir.", html);
        Assert.DoesNotContain("<textarea", html);

        using var yanit = await istemci.PostAsync(Sayfa, new FormUrlEncodedContent([]), Iptal);
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.Contains("/Hesap/ErisimEngellendi", yanit.Headers.Location!.OriginalString);
        Assert.Equal(0, gomucu.ToplamCagri);
    }

    [Theory]
    [InlineData("100000241", Roller.Ogrenci)]
    [InlineData("41008", Roller.SistemYoneticisi)]
    public async Task OgrenciVeSistemYoneticisiErisemez(string no, string rol)
    {
        using var istemci = await GirisAsync(Uygulama(new SahteMetinGomucu()), no, rol);

        using var oku = await istemci.GetAsync(Sayfa, Iptal);
        using var yaz = await istemci.PostAsync(Sayfa, new FormUrlEncodedContent([]), Iptal);

        foreach (var yanit in new[] { oku, yaz })
        {
            Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
            Assert.Contains("/Hesap/ErisimEngellendi", yanit.Headers.Location!.OriginalString);
        }
    }

    [Theory]
    [InlineData(TaslakSayfa)]
    [InlineData("/Bolum/IcerikKarsilastirma/Index/99")]
    public async Task TaslakVeOlmayanBasvuruBulunamaz(string adres)
    {
        var gomucu = new SahteMetinGomucu();
        using var istemci = await GirisAsync(Uygulama(gomucu), "41009", Roller.KomisyonBaskani);

        using var oku = await istemci.GetAsync(adres, Iptal);
        using var yaz = await GonderAsync(istemci, "diziler", adres);

        Assert.Equal(HttpStatusCode.NotFound, oku.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, yaz.StatusCode);
        Assert.Equal(0, gomucu.ToplamCagri);
    }

    [Fact]
    public async Task AyrintiSayfasindakiBaglantiYalnizcaKomisyonaGorunur()
    {
        const string ayrinti = "/Bolum/Basvurular/Ayrinti/1";
        const string baglanti = "href=\"/Bolum/IcerikKarsilastirma/Index/1\"";
        var uygulama = Uygulama(new SahteMetinGomucu());
        using var uye = await GirisAsync(uygulama, "41010", Roller.KomisyonUyesi);
        using var baskan = await GirisAsync(uygulama, "41011", Roller.BolumBaskani);

        Assert.Contains(baglanti, await uye.GetStringAsync(ayrinti, Iptal));
        Assert.DoesNotContain(baglanti, await baskan.GetStringAsync(ayrinti, Iptal));
    }

    [Fact]
    public void KarsilastirmaKararAlanlarinaVeVeritabaninaBagliDegildir()
    {
        Type[] yasak = [typeof(IntibakDbContext), typeof(KomisyonDegerlendirmeServisi)];

        foreach (var tur in new[] { typeof(IcerikKarsilastirmaController), typeof(IcerikKarsilastirmaServisi), typeof(OnnxMetinGomucu) })
        {
            Assert.DoesNotContain(tur.GetConstructors().SelectMany(k => k.GetParameters()), p => yasak.Contains(p.ParameterType));
        }
    }
}
