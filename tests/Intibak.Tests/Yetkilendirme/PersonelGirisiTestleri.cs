using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Yetkilendirme;

// Gerçek giriş akışı (Identity + çerez + politikalar); kullanıcılar bellekte ve sentetiktir.
public partial class PersonelGirisiTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    // Testing ortamında oturum çerezi yalnızca HTTPS'te gönderilir (Program.cs).
    private HttpClient Istemci() => uygulama.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost"),
    });

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex BelirtecDeseni();

    private static async Task<HttpResponseMessage> GirisYapAsync(HttpClient istemci, string no, string parola, string? donus = null)
    {
        var adres = donus is null ? "/Hesap/Giris" : $"/Hesap/Giris?returnUrl={Uri.EscapeDataString(donus)}";
        var html = await istemci.GetStringAsync(adres, TestContext.Current.CancellationToken);
        var belirtec = BelirtecDeseni().Match(html).Groups[1].Value;
        return await istemci.PostAsync(adres, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["KullaniciNo"] = no,
            ["Sifre"] = parola,
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(belirtec),
        }), TestContext.Current.CancellationToken);
    }

    private static string Konum(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        // Çerez kimlik doğrulaması mutlak, RedirectToAction göreli adres döner; yalnızca yol ve sorgu karşılaştırılır.
        var konum = yanit.Headers.Location!;
        return konum.IsAbsoluteUri ? konum.PathAndQuery : konum.OriginalString;
    }

    // ---- Giriş ----

    [Fact]
    public async Task OgrenciGirisiEskisiGibiOgrenciAlaninaGider()
    {
        await uygulama.HesapOlusturAsync("100000001", Roller.Ogrenci);
        Assert.Equal("/Ogrenci", Konum(await GirisYapAsync(Istemci(), "100000001", BellekKimlikUygulamasi.TestParolasi)));
    }

    [Theory]
    [InlineData("20001", Roller.KomisyonUyesi, "Komisyon üyesi")]
    [InlineData("20002", Roller.KomisyonBaskani, "Komisyon başkanı")]
    [InlineData("20003", Roller.BolumBaskani, "Bölüm başkanı")]
    public async Task PersonelGirisiBolumPanelineGiderVePanelAcilir(string no, string rol, string rolAdi)
    {
        await uygulama.HesapOlusturAsync(no, rol);
        var istemci = Istemci();

        Assert.Equal("/Bolum", Konum(await GirisYapAsync(istemci, no, BellekKimlikUygulamasi.TestParolasi)));

        var panel = await istemci.GetAsync("/Bolum", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
        var html = WebUtility.HtmlDecode(await panel.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Contains("Ders muafiyeti başvuruları", html);
        Assert.Contains(rolAdi, html);
    }

    [Fact]
    public async Task YanlisParolaGenelHataVerir()
    {
        await uygulama.HesapOlusturAsync("20010", Roller.KomisyonUyesi);
        var yanit = await GirisYapAsync(Istemci(), "20010", "Yanlis-Parola-123!");

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Contains("Numara veya şifre hatalı.", WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task EkraniOlmayanHesapGirisYapamaz()
    {
        await uygulama.HesapOlusturAsync("20021", null);
        var istemci = Istemci();

        var yanit = await GirisYapAsync(istemci, "20021", BellekKimlikUygulamasi.TestParolasi);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Contains("Bu hesapla şu anda giriş yapılamaz.", WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
        Assert.StartsWith("/Hesap/Giris", Konum(await istemci.GetAsync("/Bolum", TestContext.Current.CancellationToken)));
    }

    // Sistem yöneticisinin ekranı Areas/Yonetim'dir (personel hesapları); bölüm paneline giremez.
    [Fact]
    public async Task SistemYoneticisiGirisiYonetimAlaninaGider_BolumVeOgrenciAlanlarinaErisemez()
    {
        await uygulama.HesapOlusturAsync("20020", Roller.SistemYoneticisi);
        var istemci = Istemci();

        Assert.Equal("/Yonetim", Konum(await GirisYapAsync(istemci, "20020", BellekKimlikUygulamasi.TestParolasi)));

        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync("/Bolum", TestContext.Current.CancellationToken)));
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync("/Ogrenci/Basvurularim", TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task OgrenciVePersonelRoluBirlikteOlanHesapGirisYapamaz()
    {
        await uygulama.HesapOlusturAsync("20030", Roller.Ogrenci);
        using (var kapsam = uygulama.Services.CreateScope())
        {
            var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
            await kullanicilar.AddToRoleAsync((await kullanicilar.FindByNameAsync("20030"))!, Roller.KomisyonUyesi);
        }

        var yanit = await GirisYapAsync(Istemci(), "20030", BellekKimlikUygulamasi.TestParolasi);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
    }

    // ---- Dönüş adresi kullanıcının kendi alanında olmalı ----

    [Fact]
    public async Task OgrenciKendiAlanindakiDonusAdresineGider()
    {
        await uygulama.HesapOlusturAsync("100000040", Roller.Ogrenci);
        Assert.Equal("/Ogrenci/Profilim", Konum(await GirisYapAsync(Istemci(), "100000040", BellekKimlikUygulamasi.TestParolasi, "/Ogrenci/Profilim")));
    }

    [Fact]
    public async Task PersonelOgrenciAlanindakiDonusAdresineGitmez()
    {
        await uygulama.HesapOlusturAsync("20041", Roller.KomisyonUyesi);
        Assert.Equal("/Bolum", Konum(await GirisYapAsync(Istemci(), "20041", BellekKimlikUygulamasi.TestParolasi, "/Ogrenci/Profilim")));
    }

    [Fact]
    public async Task HariciDonusAdresineGidilmez()
    {
        await uygulama.HesapOlusturAsync("20042", Roller.BolumBaskani);
        Assert.Equal("/Bolum", Konum(await GirisYapAsync(Istemci(), "20042", BellekKimlikUygulamasi.TestParolasi, "https://kotu.example/Bolum")));
    }

    // ---- Alanlar arası erişim ----

    [Fact]
    public async Task OgrenciPersonelAlaninaErisemez()
    {
        await uygulama.HesapOlusturAsync("100000050", Roller.Ogrenci);
        var istemci = Istemci();
        await GirisYapAsync(istemci, "100000050", BellekKimlikUygulamasi.TestParolasi);

        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync("/Bolum", TestContext.Current.CancellationToken)));
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync("/Bolum/AnaSayfa/Index", TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData("20060", Roller.KomisyonUyesi)]
    [InlineData("20061", Roller.BolumBaskani)]
    public async Task PersonelOgrenciAlaninaErisemez(string no, string rol)
    {
        await uygulama.HesapOlusturAsync(no, rol);
        var istemci = Istemci();
        await GirisYapAsync(istemci, no, BellekKimlikUygulamasi.TestParolasi);

        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync("/Ogrenci/Basvurularim", TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData("/Bolum")]
    [InlineData("/Bolum/AnaSayfa")]
    public async Task OturumsuzKullaniciBolumAlaniniGoremez(string adres)
    {
        Assert.StartsWith("/Hesap/Giris", Konum(await Istemci().GetAsync(adres, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task IstemcidenGelenRolBasligiDikkateAlinmaz()
    {
        var istek = new HttpRequestMessage(HttpMethod.Get, "/Bolum");
        istek.Headers.Add("X-Test-OgrenciNo", "20070");
        istek.Headers.Add("X-Test-Rol", Roller.KomisyonBaskani);

        Assert.StartsWith("/Hesap/Giris", Konum(await Istemci().SendAsync(istek, TestContext.Current.CancellationToken)));
    }

    // ---- Uç nokta envanteri ----

    [Fact]
    public void BolumAlanindakiHerControllerBolumPaneliPolitikasiIster()
    {
        var controllerlar = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && t.GetCustomAttribute<AreaAttribute>()?.RouteValue == "Bolum")
            .ToList();

        Assert.NotEmpty(controllerlar);
        Assert.All(controllerlar, c =>
        {
            Assert.Equal(Politikalar.BolumPaneli, c.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
            Assert.Null(c.GetCustomAttribute<AllowAnonymousAttribute>());
            Assert.All(c.GetMethods(), m => Assert.Null(m.GetCustomAttribute<AllowAnonymousAttribute>()));
        });
    }

    [Fact]
    public void OturumsuzErisimYalnizcaIzinVerilenUclardadir()
    {
        var anonim = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<NonActionAttribute>() is null)
                .Where(m => t.GetCustomAttribute<AllowAnonymousAttribute>() is not null || m.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
                .Select(m => $"{t.Name}.{m.Name}"))
            .Distinct().Order().ToList();

        Assert.Equal(["HesapController.Cikis", "HesapController.ErisimEngellendi", "HesapController.Giris", "HesapController.SifremiUnuttum", "HesapController.SifreYenile"],
            anonim.Where(a => a.StartsWith("HesapController.")).ToList());
        // KurumsalController.Aydinlatma: kişisel veri girilmeden okunabilmesi gereken statik aydınlatma sayfası (AŞ8).
        Assert.Equal(["DemoController.Posta", "KurumsalController.Aydinlatma", "OgrenciKayitController.Dogrula", "OgrenciKayitController.Index"],
            anonim.Where(a => !a.StartsWith("HesapController.") && !a.StartsWith("HomeController.")).ToList());
    }

    // Personel hesabı açan ve rol değiştiren servis yalnızca sistem yöneticisi ekranından (Areas/Yonetim, SistemYonetimi
    // politikası) kullanılır; başka hiçbir controller bu servise, hesap işlemine veya rol yöneticisine ulaşamaz.
    [Fact]
    public void YalnizcaYonetimAlaniPersonelHesabiYonetebilir()
    {
        var yasak = new[] { typeof(PersonelHesapServisi), typeof(IHesapIslemi), typeof(RoleManager<IdentityRole>) };
        var controllerlar = typeof(Program).Assembly.GetTypes().Where(t => typeof(Controller).IsAssignableFrom(t)).ToList();

        var yonetebilenler = controllerlar
            .Where(c => c.GetConstructors().SelectMany(k => k.GetParameters()).Any(p => yasak.Contains(p.ParameterType)))
            .ToList();

        var yonetici = Assert.Single(yonetebilenler);
        Assert.Equal("Yonetim", yonetici.GetCustomAttribute<AreaAttribute>()?.RouteValue);
        Assert.Equal(Politikalar.SistemYonetimi, yonetici.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        // Ekran hesap işlemini doğrudan değil, servisin kuralları üzerinden yapar.
        var dogrudanKullanilamaz = new[] { typeof(IHesapIslemi), typeof(RoleManager<IdentityRole>) };
        Assert.All(yonetici.GetConstructors().SelectMany(k => k.GetParameters()),
            p => Assert.DoesNotContain(p.ParameterType, dogrudanKullanilamaz));
    }
}
