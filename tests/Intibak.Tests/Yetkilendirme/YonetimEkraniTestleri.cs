using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Intibak.Web.Areas.Yonetim.Controllers;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Yetkilendirme;

// Sistem yöneticisinin personel hesap ekranı (Areas/Yonetim): gerçek giriş, çerez, anti-forgery ve politikalarla uçtan uca;
// kullanıcılar ve denetim kaydı bellekte, parolalar sentetiktir. Sınıftaki testler aynı depoyu paylaşır; her test kendi numaralarını kullanır.
public sealed partial class YonetimEkraniTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private const string Adres = "/Yonetim/PersonelHesaplari";
    private const string YeniParola = "Yonetim-Ekrani-Sifre-4471!";

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex BelirtecDeseni();

    private async Task<HttpClient> GirisAsync(string no, string rol)
    {
        if (!uygulama.Depo.Var(no)) await uygulama.HesapOlusturAsync(no, rol);
        var istemci = uygulama.CerezliIstemci();
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    private static async Task<string> BelirtecAsync(HttpClient istemci)
    {
        var eslesme = BelirtecDeseni().Match(await istemci.GetStringAsync(Adres, Iptal));
        Assert.True(eslesme.Success);
        return WebUtility.HtmlDecode(eslesme.Groups[1].Value);
    }

    private static Task<HttpResponseMessage> GonderAsync(HttpClient istemci, string yol, Dictionary<string, string> alanlar, string? belirtec)
    {
        if (belirtec is not null) alanlar["__RequestVerificationToken"] = belirtec;
        return istemci.PostAsync($"{Adres}/{yol}", new FormUrlEncodedContent(alanlar), Iptal);
    }

    private static Task<HttpResponseMessage> OlusturAsync(HttpClient istemci, string belirtec, string no, string adSoyad, string rol,
        string parola = YeniParola, string? tekrar = null) =>
        GonderAsync(istemci, "Olustur", new()
        {
            ["KullaniciAdi"] = no,
            ["AdSoyad"] = adSoyad,
            ["Rol"] = rol,
            ["Parola"] = parola,
            ["ParolaTekrar"] = tekrar ?? parola,
        }, belirtec);

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private static string Konum(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        var konum = yanit.Headers.Location!;
        return konum.IsAbsoluteUri ? konum.PathAndQuery : konum.OriginalString;
    }

    private async Task<IList<string>> RollerAsync(string no)
    {
        using var kapsam = uygulama.Services.CreateScope();
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        return await kullanicilar.GetRolesAsync((await kullanicilar.FindByNameAsync(no))!);
    }

    private async Task<Kullanici> KullaniciAsync(string no)
    {
        using var kapsam = uygulama.Services.CreateScope();
        return (await kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>().FindByNameAsync(no))!;
    }

    // ---- Yetki ----

    [Theory]
    [InlineData("50001", Roller.Ogrenci)]
    [InlineData("50002", Roller.KomisyonUyesi)]
    [InlineData("50003", Roller.KomisyonBaskani)]
    [InlineData("50004", Roller.BolumBaskani)]
    public async Task SistemYoneticisiDisindakiRollerEkraniGoremezVeIslemYapamaz(string no, string rol)
    {
        var istemci = await GirisAsync(no, rol);
        await uygulama.HesapOlusturAsync($"{no}9", Roller.KomisyonUyesi);

        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync(Adres, Iptal)));
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync("/Yonetim", Iptal)));

        // Geçerli bir belirteç elde etmek için bir yöneticinin sayfası kullanılamaz; belirteçsiz POST da yetkiden önce reddedilir.
        var olustur = await OlusturAsync(istemci, "", $"{no}8", "Yetkisiz Kişi", Roller.KomisyonUyesi);
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(olustur));
        var rolDegistir = await GonderAsync(istemci, "RolDegistir", new() { ["KullaniciAdi"] = $"{no}9", ["Rol"] = Roller.BolumBaskani }, null);
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(rolDegistir));

        Assert.False(uygulama.Depo.Var($"{no}8"));
        Assert.Equal([Roller.KomisyonUyesi], await RollerAsync($"{no}9"));
    }

    [Fact]
    public async Task OturumsuzKullaniciGiriseYonlendirilirVeIslemYapamaz()
    {
        var istemci = uygulama.CerezliIstemci();

        Assert.StartsWith("/Hesap/Giris", Konum(await istemci.GetAsync(Adres, Iptal)));
        Assert.StartsWith("/Hesap/Giris", Konum(await istemci.GetAsync("/Yonetim", Iptal)));
        Assert.StartsWith("/Hesap/Giris", Konum(await OlusturAsync(istemci, "", "50010", "Oturumsuz", Roller.KomisyonUyesi)));
        Assert.StartsWith("/Hesap/Giris", Konum(await GonderAsync(istemci, "RolDegistir", new() { ["KullaniciAdi"] = "50010", ["Rol"] = Roller.BolumBaskani }, null)));
        Assert.False(uygulama.Depo.Var("50010"));
    }

    [Fact]
    public async Task SistemYoneticisiEkraniAcarVeYonetimKokuEkranaYonlendirir()
    {
        var istemci = await GirisAsync("50020", Roller.SistemYoneticisi);

        var kok = await istemci.GetAsync("/Yonetim", Iptal);
        Assert.Equal(Adres, Konum(kok));

        var yanit = await istemci.GetAsync(Adres, Iptal);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var html = await MetinAsync(yanit);
        Assert.Contains("Personel hesapları", html);
        Assert.Contains("Yeni personel hesabı", html);
        Assert.Contains("Sistem yöneticisi", html);
        Assert.Contains("type=\"password\"", html);
    }

    [Fact]
    public async Task ListePersonelVeYoneticiyiGosterir_OgrenciyiGostermez_KendiSatiriIsaretlenir()
    {
        await uygulama.HesapOlusturAsync("100000777", Roller.Ogrenci);
        await uygulama.HesapOlusturAsync("50031", Roller.KomisyonUyesi);
        await uygulama.HesapOlusturAsync("50032", Roller.BolumBaskani);
        var istemci = await GirisAsync("50030", Roller.SistemYoneticisi);

        var html = await MetinAsync(await istemci.GetAsync(Adres, Iptal));

        Assert.Contains("50031", html);
        Assert.Contains("Test 50032", html);
        Assert.Contains("Komisyon üyesi", html);
        Assert.Contains("Bölüm başkanı", html);
        Assert.Contains("(siz)", html);
        Assert.DoesNotContain("100000777", html);

        // Kendi satırında ve yönetici satırlarında rol değiştirme formu yoktur; yalnızca personel satırlarında vardır.
        Assert.DoesNotContain("aria-label=\"50030 numaralı hesabın yeni rolü\"", html);
        Assert.Contains("aria-label=\"50031 numaralı hesabın yeni rolü\"", html);
    }

    // ---- Anti-forgery ----

    [Fact]
    public async Task BelirtecsizVeGecersizBelirtecliPostReddedilir()
    {
        var istemci = await GirisAsync("50040", Roller.SistemYoneticisi);
        await uygulama.HesapOlusturAsync("50041", Roller.KomisyonUyesi);

        var belirtecsiz = await OlusturAsync(istemci, "", "50042", "Belirteçsiz", Roller.KomisyonUyesi);
        var gecersiz = await OlusturAsync(istemci, "gecersiz-belirtec", "50043", "Geçersiz", Roller.KomisyonUyesi);
        var rolBelirtecsiz = await GonderAsync(istemci, "RolDegistir", new() { ["KullaniciAdi"] = "50041", ["Rol"] = Roller.BolumBaskani }, null);

        Assert.Equal(HttpStatusCode.BadRequest, belirtecsiz.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, gecersiz.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rolBelirtecsiz.StatusCode);
        Assert.False(uygulama.Depo.Var("50042"));
        Assert.False(uygulama.Depo.Var("50043"));
        Assert.Equal([Roller.KomisyonUyesi], await RollerAsync("50041"));
    }

    // ---- Hesap oluşturma ----

    [Fact]
    public async Task HesapOlusturulur_DenetimeYoneticiyleYazilir_ParolaHicYerdeGorunmez_YeniHesapGirisYapar()
    {
        var yonetici = await GirisAsync("50050", Roller.SistemYoneticisi);
        var yoneticiId = (await KullaniciAsync("50050")).Id;
        var belirtec = await BelirtecAsync(yonetici);

        var yanit = await OlusturAsync(yonetici, belirtec, " 50051 ", "  Yeni Personel  ", Roller.KomisyonUyesi);

        Assert.Equal(Adres, Konum(yanit));
        Assert.Equal([Roller.KomisyonUyesi], await RollerAsync("50051"));
        Assert.Equal("Yeni Personel", (await KullaniciAsync("50051")).AdSoyad);

        // Yönlendirilen sayfa bildirimi gösterir; parola sayfada, günlükte ve denetim kaydında yoktur.
        var sayfa = await MetinAsync(await yonetici.GetAsync(Adres, Iptal));
        Assert.Contains("Hesap oluşturuldu: 50051 (KomisyonUyesi).", sayfa);
        Assert.DoesNotContain(YeniParola, sayfa);
        Assert.DoesNotContain(uygulama.Gunlukler.Iletiler, i => i.Contains(YeniParola));
        Assert.Contains(uygulama.Gunlukler.Iletiler, i => i.Contains("Personel hesabı oluşturuldu: 50051"));

        var hedefId = (await KullaniciAsync("50051")).Id;
        var kayit = Assert.Single(uygulama.Denetim.Girdiler,
            g => g.Tur == IslemTuru.PersonelHesabiOlusturuldu && g.AyrintiJson.Contains(hedefId));
        Assert.Equal(yoneticiId, kayit.Aktor.Id);
        Assert.Equal("50050", kayit.Aktor.Ad);
        Assert.Equal(Roller.SistemYoneticisi, kayit.Aktor.Rol);
        Assert.DoesNotContain(YeniParola, kayit.AyrintiJson);
        Assert.DoesNotContain(uygulama.Denetim.Girdiler, g => g.AyrintiJson.Contains(YeniParola));

        // Hesap sahibi verilen ilk parolayla giriş yapar ve bölüm paneline gider.
        var yeni = uygulama.CerezliIstemci();
        Assert.Equal("/Bolum", Konum(await BellekKimlikUygulamasi.GirisYapAsync(yeni, "50051", YeniParola)));
    }

    [Fact]
    public async Task ParolalarUyusmazsaHesapAcilmaz_ParolaSayfayaGeriYazilmaz()
    {
        var istemci = await GirisAsync("50060", Roller.SistemYoneticisi);
        var belirtec = await BelirtecAsync(istemci);
        const string uyusmayan = "Baska-Parola-9981!";

        var yanit = await OlusturAsync(istemci, belirtec, "50061", "Uyuşmayan Parola", Roller.KomisyonUyesi, YeniParola, uyusmayan);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        var html = await MetinAsync(yanit);
        Assert.Contains("Parolalar birbirinden farklı.", html);
        Assert.Contains("50061", html); // numara forma geri yazılır, parola yazılmaz
        Assert.DoesNotContain(YeniParola, html);
        Assert.DoesNotContain(uyusmayan, html);
        Assert.False(uygulama.Depo.Var("50061"));
    }

    [Fact]
    public async Task ZayifParolaTurkceHataVerir_HesapAcilmaz()
    {
        var istemci = await GirisAsync("50070", Roller.SistemYoneticisi);
        var belirtec = await BelirtecAsync(istemci);

        var yanit = await OlusturAsync(istemci, belirtec, "50071", "Zayıf Parola", Roller.KomisyonUyesi, "kisaparola", "kisaparola");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        Assert.Contains("Parola en az 10 karakter olmalı", await MetinAsync(yanit));
        Assert.False(uygulama.Depo.Var("50071"));
    }

    [Theory]
    [InlineData(Roller.Ogrenci)]
    [InlineData(Roller.SistemYoneticisi)]
    [InlineData("Yonetici")]
    [InlineData("")]
    public async Task OgrenciVeSistemYoneticisiRoluEkrandanVerilemez(string rol)
    {
        var istemci = await GirisAsync("50089", Roller.SistemYoneticisi);
        var belirtec = await BelirtecAsync(istemci);
        var no = $"5008{rol.Length}";

        var yanit = await OlusturAsync(istemci, belirtec, no, "Yetkisiz Rol", rol);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        Assert.False(uygulama.Depo.Var(no));
        Assert.DoesNotContain(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.PersonelHesabiOlusturuldu && g.Aktor.Ad == "50089");
    }

    [Fact]
    public async Task VarOlanNumaraylaIkinciHesapAcilmaz_MevcutHesapDegismez()
    {
        await uygulama.HesapOlusturAsync("50090", Roller.Ogrenci);
        var istemci = await GirisAsync("50091", Roller.SistemYoneticisi);
        var belirtec = await BelirtecAsync(istemci);

        var yanit = await OlusturAsync(istemci, belirtec, "50090", "Çakışan Numara", Roller.BolumBaskani);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, yanit.StatusCode);
        Assert.Contains("zaten var", await MetinAsync(yanit));
        Assert.Equal([Roller.Ogrenci], await RollerAsync("50090"));
    }

    // ---- Rol değiştirme ----

    [Fact]
    public async Task RolDegisir_DamgaYenilenir_DenetimeYoneticiyleYazilir()
    {
        var yonetici = await GirisAsync("50100", Roller.SistemYoneticisi);
        var yoneticiId = (await KullaniciAsync("50100")).Id;
        await uygulama.HesapOlusturAsync("50101", Roller.KomisyonUyesi);
        var hedef = await KullaniciAsync("50101");
        var damga = hedef.SecurityStamp;
        var belirtec = await BelirtecAsync(yonetici);

        var yanit = await GonderAsync(yonetici, "RolDegistir", new() { ["KullaniciAdi"] = "50101", ["Rol"] = Roller.BolumBaskani }, belirtec);

        Assert.Equal(Adres, Konum(yanit));
        Assert.Equal([Roller.BolumBaskani], await RollerAsync("50101"));
        Assert.NotEqual(damga, (await KullaniciAsync("50101")).SecurityStamp);
        Assert.Contains("Rol değiştirildi: 50101", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));

        var kayit = Assert.Single(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.PersonelRoluDegistirildi && g.AyrintiJson.Contains(hedef.Id));
        Assert.Equal(yoneticiId, kayit.Aktor.Id);
        Assert.Equal(Roller.SistemYoneticisi, kayit.Aktor.Rol);
        Assert.Contains(Roller.BolumBaskani, kayit.AyrintiJson);
    }

    [Fact]
    public async Task YeniBaskanAtanincaOncekiBaskanUyeOlur_ikisiYoneticiyleDenetlenir()
    {
        var yonetici = await GirisAsync("50110", Roller.SistemYoneticisi);
        var yoneticiId = (await KullaniciAsync("50110")).Id;
        await uygulama.HesapOlusturAsync("50111", Roller.KomisyonBaskani);
        await uygulama.HesapOlusturAsync("50112", Roller.KomisyonUyesi);
        var belirtec = await BelirtecAsync(yonetici);

        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "RolDegistir", new() { ["KullaniciAdi"] = "50112", ["Rol"] = Roller.KomisyonBaskani }, belirtec)));

        Assert.Equal([Roller.KomisyonBaskani], await RollerAsync("50112"));
        Assert.Equal([Roller.KomisyonUyesi], await RollerAsync("50111"));
        Assert.Equal(["50112"], uygulama.Depo.RoldekiKullanicilar(Roller.KomisyonBaskani).Where(n => n is "50111" or "50112").ToList());
        var onceki = (await KullaniciAsync("50111")).Id;
        var kayit = Assert.Single(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.PersonelRoluDegistirildi && g.AyrintiJson.Contains(onceki));
        Assert.Equal(yoneticiId, kayit.Aktor.Id);
    }

    [Fact]
    public async Task KendiHesabininRoluDegistirilemez()
    {
        var yonetici = await GirisAsync("50120", Roller.SistemYoneticisi);
        var belirtec = await BelirtecAsync(yonetici);
        var oncekiKayit = uygulama.Denetim.Girdiler.Count;

        var yanit = await GonderAsync(yonetici, "RolDegistir", new() { ["KullaniciAdi"] = "50120", ["Rol"] = Roller.KomisyonUyesi }, belirtec);

        Assert.Equal(Adres, Konum(yanit));
        Assert.Contains("Kendi hesabınızın rolü bu ekrandan değiştirilemez.", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));
        Assert.Equal([Roller.SistemYoneticisi], await RollerAsync("50120"));
        Assert.Equal(oncekiKayit, uygulama.Denetim.Girdiler.Count);
    }

    [Theory]
    [InlineData("50130", Roller.SistemYoneticisi)]
    [InlineData("100000130", Roller.Ogrenci)]
    public async Task BaskaBirYoneticininVeOgrencininRoluDegistirilemez_YoneticiSayisiAzalmaz(string no, string rol)
    {
        await uygulama.HesapOlusturAsync(no, rol);
        var yonetici = await GirisAsync("50131", Roller.SistemYoneticisi);
        var belirtec = await BelirtecAsync(yonetici);
        var yoneticiSayisi = uygulama.Depo.RoldekiKullanicilar(Roller.SistemYoneticisi).Count;

        var yanit = await GonderAsync(yonetici, "RolDegistir", new() { ["KullaniciAdi"] = no, ["Rol"] = Roller.KomisyonUyesi }, belirtec);

        Assert.Equal(Adres, Konum(yanit));
        Assert.Contains("personel hesabı yok", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));
        Assert.Equal([rol], await RollerAsync(no));
        Assert.Equal(yoneticiSayisi, uygulama.Depo.RoldekiKullanicilar(Roller.SistemYoneticisi).Count);
    }

    [Theory]
    [InlineData(Roller.Ogrenci)]
    [InlineData(Roller.SistemYoneticisi)]
    [InlineData("")]
    public async Task PersoneleOgrenciVeSistemYoneticisiRoluVerilemez(string rol)
    {
        var no = $"5014{rol.Length}";
        await uygulama.HesapOlusturAsync(no, Roller.KomisyonUyesi);
        var yonetici = await GirisAsync("50149", Roller.SistemYoneticisi);
        var belirtec = await BelirtecAsync(yonetici);

        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "RolDegistir", new() { ["KullaniciAdi"] = no, ["Rol"] = rol }, belirtec)));

        Assert.Equal([Roller.KomisyonUyesi], await RollerAsync(no));
    }

    [Fact]
    public async Task OlmayanHesabinRoluDegistirilemez()
    {
        var yonetici = await GirisAsync("50150", Roller.SistemYoneticisi);
        var belirtec = await BelirtecAsync(yonetici);

        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "RolDegistir", new() { ["KullaniciAdi"] = "59999", ["Rol"] = Roller.KomisyonUyesi }, belirtec)));

        Assert.Contains("personel hesabı yok", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));
        Assert.False(uygulama.Depo.Var("59999"));
    }

    // ---- Uç nokta envanteri ----

    [Fact]
    public void YonetimAlanindakiHerUcNoktaSistemYonetimiPolitikasiniAcikcaIster()
    {
        var controllerlar = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && t.GetCustomAttribute<AreaAttribute>()?.RouteValue == "Yonetim")
            .ToList();

        Assert.Contains(typeof(PersonelHesaplariController), controllerlar);
        Assert.All(controllerlar, c =>
        {
            Assert.Equal(Politikalar.SistemYonetimi, c.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
            Assert.Null(c.GetCustomAttribute<AllowAnonymousAttribute>());

            var eylemler = c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<NonActionAttribute>() is null).ToList();
            Assert.NotEmpty(eylemler);
            Assert.All(eylemler, m =>
            {
                // Politika eylem düzeyinde de açıkça yazılıdır; AllowAnonymous yoktur.
                Assert.Equal(Politikalar.SistemYonetimi, m.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
                Assert.Null(m.GetCustomAttribute<AllowAnonymousAttribute>());
                var yontemler = m.GetCustomAttributes<HttpMethodAttribute>().SelectMany(a => a.HttpMethods).ToList();
                Assert.Single(yontemler); // her eylem tek ve açık bir HTTP yöntemine bağlıdır
            });
        });

        var postlar = controllerlar.SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any(a => a.HttpMethods.Contains("POST")))
            .Select(m => m.Name).Order().ToList();
        Assert.Equal(["Ac", "Kapat", "Olustur", "RolDegistir"], postlar); // yalnızca bu dört yazma eylemi vardır; silme yok
    }

    [Fact]
    public void ParolaKuraliIdentityAyariylaAyni()
    {
        var secenekler = uygulama.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<IdentityOptions>>().Value;

        Assert.Equal(PersonelHesapKurallari.ParolaEnAz, secenekler.Password.RequiredLength);
        Assert.True(secenekler.Password.RequireDigit && secenekler.Password.RequireLowercase
                    && secenekler.Password.RequireUppercase && secenekler.Password.RequireNonAlphanumeric);
    }
}
