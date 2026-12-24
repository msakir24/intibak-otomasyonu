using System.Net;
using System.Reflection;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Intibak.Tests.Yetkilendirme;

/// <summary>
/// Uygulamanın gerçek ara katman zinciri üzerinden sunucu tarafı erişim denetimi. "Testing" ortamında çalışır:
/// User Secrets ve geliştirme hesapları yüklenmez. Bağlantı dizesi geçersiz bir yer tutucudur; bu testlerdeki
/// isteklerin hiçbiri veritabanına gitmez (oturumsuz istek veritabanına sorulmadan reddedilir).
/// </summary>
public sealed class TestUygulamasi : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:IntibakOtomasyonu", "Server=veritabani-yok.invalid;Database=Yok;Connect Timeout=1");
    }
}

public class ErisimTestleri(TestUygulamasi uygulama) : IClassFixture<TestUygulamasi>
{
    private HttpClient Istemci() => uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Theory]
    [InlineData("/Ogrenci")]
    [InlineData("/Ogrenci/AnaSayfa?ornek=taslak")]
    [InlineData("/Ogrenci/Mufredat")]
    [InlineData("/Ogrenci/Basvurularim")]
    [InlineData("/Ogrenci/Basvurularim/Yeni")]
    [InlineData("/Ogrenci/Basvurularim/YazOkulu")]
    [InlineData("/Ogrenci/Basvurularim/Duzenle/1")]
    [InlineData("/Ogrenci/Basvurularim/Belgeler/1")]
    [InlineData("/Ogrenci/Basvurularim/Belge/1?belgeId=1")]
    [InlineData("/Ogrenci/Basvurularim/DersDuzenle/1?dersId=1")]
    [InlineData("/Ogrenci/Basvurularim/Talep/1")]
    [InlineData("/Ogrenci/Basvurularim/Gonder/1")]
    [InlineData("/Ogrenci/Belgelerim")]
    [InlineData("/Ogrenci/Profilim")]
    public async Task OturumsuzOgrenciSayfasiGiriseYonlendirir(string adres)
    {
        var yanit = await Istemci().GetAsync(adres, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.StartsWith("/Hesap/Giris?ReturnUrl=", yanit.Headers.Location!.PathAndQuery);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Hesap/Giris")]
    [InlineData("/Hesap/SifremiUnuttum")]
    public async Task GirisSayfalariOturumsuzAcilir(string adres)
    {
        var yanit = await Istemci().GetAsync(adres, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
    }

    [Fact]
    public async Task GirisFormuAntiForgeryBelirteciIcerir()
    {
        var html = await Istemci().GetStringAsync("/Hesap/Giris", TestContext.Current.CancellationToken);
        Assert.Contains("__RequestVerificationToken", html);
    }

    [Theory]
    [InlineData("/Hesap/Giris")]
    [InlineData("/Hesap/Cikis")]
    public async Task BelirtecsizPostReddedilir(string adres)
    {
        var icerik = new FormUrlEncodedContent(new Dictionary<string, string> { ["KullaniciNo"] = "999900001", ["Sifre"] = "x" });
        var yanit = await Istemci().PostAsync(adres, icerik, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
    }

    // Yetkilendirme anti-forgery denetiminden önce çalışır: oturumsuz değişiklik isteği işlenmeden girişe yönlendirilir.
    [Theory]
    [InlineData("/Ogrenci/Basvurularim/Yeni")]
    [InlineData("/Ogrenci/Basvurularim/Duzenle/1")]
    [InlineData("/Ogrenci/Basvurularim/Sil/1")]
    [InlineData("/Ogrenci/Basvurularim/BelgeYukle/1")]
    [InlineData("/Ogrenci/Basvurularim/BelgeSil/1?belgeId=1")]
    [InlineData("/Ogrenci/Basvurularim/DersEkle/1")]
    [InlineData("/Ogrenci/Basvurularim/DersDuzenle/1?dersId=1")]
    [InlineData("/Ogrenci/Basvurularim/DersSil/1?dersId=1")]
    [InlineData("/Ogrenci/Basvurularim/Talep/1")]
    [InlineData("/Ogrenci/Basvurularim/Gonder/1")]
    [InlineData("/Ogrenci/Profilim")]
    public async Task OturumsuzPostGiriseYonlendirilir(string adres)
    {
        var yanit = await Istemci().PostAsync(adres, new FormUrlEncodedContent([]), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.StartsWith("/Hesap/Giris?ReturnUrl=", yanit.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public void OgrenciAlanindakiHerControllerOgrenciPolitikasiIster()
    {
        var controllerlar = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && t.GetCustomAttribute<AreaAttribute>()?.RouteValue == "Ogrenci")
            .ToList();

        Assert.NotEmpty(controllerlar);
        Assert.All(controllerlar, c =>
        {
            Assert.Equal(Politikalar.Ogrenci, c.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
            Assert.Null(c.GetCustomAttribute<AllowAnonymousAttribute>());
        });
    }
}
