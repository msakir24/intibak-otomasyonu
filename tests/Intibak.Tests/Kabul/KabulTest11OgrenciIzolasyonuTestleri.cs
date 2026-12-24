using System.Net;
using System.Reflection;
using System.Security.Claims;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Kabul;

/// <summary>
/// Yönerge Md. 33 kabul testi 11: "Bir öğrenci başka öğrencinin dosyasına erişemez." SQL Server gerekmez.
/// Gerçek alan sınıfları (başvuru, belge) ve gerçek yetki işleyicisi kullanılır; kimlikler sentetiktir. Öğrenci alanındaki
/// uçların HTTP düzeyinde (başka öğrencinin belgesi, dilekçesi) sınanması veritabanı gerektirir ve
/// `SqlServerBasvuruAkisTestleri` içindedir; bu ortamda atlanır.
/// </summary>
public class KabulTest11OgrenciIzolasyonuTestleri(KabulUygulamasi uygulama) : IClassFixture<KabulUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    private static readonly IAuthorizationService Yetki = YetkiServisi();

    private static IAuthorizationService YetkiServisi()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationBuilder().PolitikalariEkle();
        services.AddSingleton<IAuthorizationHandler, KayitYetkiIsleyicisi>();
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal Ogrenci(string id) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, Roller.Ogrenci)], "Test"));

    private static MuafiyetBasvurusu Basvuru(string sahip, BasvuruDurumu durum)
    {
        var kullanici = new Kullanici { Id = sahip, UserName = sahip, AdSoyad = $"Sentetik {sahip}" };
        var basvuru = new MuafiyetBasvurusu
        {
            Id = 1, BasvuruNo = "M-2026-90010", OgrenciKullaniciId = sahip, Ogrenci = kullanici, Durum = durum,
        };
        basvuru.Belgeler.Add(new Belge
        {
            Id = 5, BasvuruId = 1, Basvuru = basvuru, Tur = BelgeTuru.Transkript, OrijinalAd = "t.pdf", DepoAdi = "yok", Sha256 = "yok",
        });
        return basvuru;
    }

    [Theory]
    [InlineData(BasvuruDurumu.Taslak)]
    [InlineData(BasvuruDurumu.Yeni)]
    public async Task Kabul11_OgrenciBaskasininBasvurusunuGoremezDuzenleyemez(BasvuruDurumu durum)
    {
        var basvuru = Basvuru("ogr-2", durum);

        Assert.False((await Yetki.AuthorizeAsync(Ogrenci("ogr-1"), basvuru, KayitIslemleri.Goruntule)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(Ogrenci("ogr-1"), basvuru, KayitIslemleri.OgrenciDuzenle)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(Ogrenci("ogr-1"), basvuru, KayitIslemleri.Degerlendir)).Succeeded);
    }

    [Theory]
    [InlineData(BasvuruDurumu.Taslak)]
    [InlineData(BasvuruDurumu.Yeni)]
    public async Task Kabul11_OgrenciBaskasininBelgesiniIndiremez(BasvuruDurumu durum)
    {
        var belge = Basvuru("ogr-2", durum).Belgeler.Single();

        Assert.False((await Yetki.AuthorizeAsync(Ogrenci("ogr-1"), belge, KayitIslemleri.Goruntule)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(Ogrenci("ogr-1"), belge, KayitIslemleri.OgrenciDuzenle)).Succeeded);
    }

    [Fact]
    public async Task Kabul11_OgrenciKendiBasvurusunuVeBelgesiniGorur()
    {
        var basvuru = Basvuru("ogr-1", BasvuruDurumu.Taslak);

        Assert.True((await Yetki.AuthorizeAsync(Ogrenci("ogr-1"), basvuru, KayitIslemleri.Goruntule)).Succeeded);
        Assert.True((await Yetki.AuthorizeAsync(Ogrenci("ogr-1"), basvuru.Belgeler.Single(), KayitIslemleri.Goruntule)).Succeeded);
    }

    /// <summary>
    /// Kimlik istekten alınmaz (proje notları §3): öğrenci alanındaki hiçbir eylem, parametresi veya bağlanan modeli
    /// kullanıcı/öğrenci kimliği taşımaz; öğrenci hangi kayda erişeceğini oturumundan alır.
    /// </summary>
    [Fact]
    public void Kabul11_OgrenciAlanindaKimlikIstektenAlinmaz()
    {
        string[] yasakli = ["kullaniciid", "ogrenciid", "ogrencikullaniciid", "ogrenci", "ogrenciNo", "userid", "kullanici"];
        var eylemler = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && t.GetCustomAttribute<AreaAttribute>()?.RouteValue == "Ogrenci")
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any() || m.ReturnType.IsAssignableTo(typeof(Task)))
            .ToList();

        Assert.NotEmpty(eylemler);
        foreach (var eylem in eylemler)
        {
            foreach (var p in eylem.GetParameters().Where(p => p.ParameterType != typeof(CancellationToken)))
            {
                Assert.DoesNotContain(p.Name!.ToLowerInvariant(), yasakli.Select(y => y.ToLowerInvariant()));
                if (p.ParameterType.IsClass && p.ParameterType != typeof(string))
                {
                    var ozellikler = p.ParameterType.GetProperties().Select(o => o.Name.ToLowerInvariant()).ToList();
                    Assert.DoesNotContain(ozellikler, ad => yasakli.Select(y => y.ToLowerInvariant()).Contains(ad));
                }
            }
        }
    }

    /// <summary>Öğrenci rolüyle personel (başka öğrencilerin kayıtlarının bulunduğu) alanındaki belge ve dilekçe uçlarına girilemez.</summary>
    [Theory]
    [InlineData("/Bolum/Basvurular/Ayrinti/1")]
    [InlineData("/Bolum/Basvurular/Belge/1?belgeId=11")]
    [InlineData("/Bolum/Basvurular/KararPdf/1")]
    [InlineData("/Bolum/Yazilar/Pdf/1")]
    public async Task Kabul11_OgrenciOturumuyla_BaskalarininKayitlarinaHttpIleErisilemez(string adres)
    {
        using var istemci = await uygulama.OturumAcAsync("100000231", Roller.Ogrenci);

        using var yanit = await istemci.GetAsync(adres, Iptal);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        var konum = yanit.Headers.Location!;
        Assert.StartsWith("/Hesap/ErisimEngellendi", konum.IsAbsoluteUri ? konum.PathAndQuery : konum.OriginalString);
    }
}
