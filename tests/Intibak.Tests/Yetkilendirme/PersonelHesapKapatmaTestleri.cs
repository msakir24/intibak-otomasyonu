using System.Net;
using System.Text.RegularExpressions;
using Intibak.Web.Areas.Yonetim.Controllers;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Yetkilendirme;

// Personel hesabı kapatma/açma (sistem yöneticisi ekranı): gerçek giriş, çerez, anti-forgery ve politikalarla uçtan uca;
// kullanıcılar ve denetim kaydı bellekte, parolalar sentetiktir. Giriş hız sınırı (dakikada 30) nedeniyle bu sınıf kendi
// uygulamasını kullanır ve toplam giriş sayısı düşük tutulur.
public sealed partial class PersonelHesapKapatmaTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private const string Adres = "/Yonetim/PersonelHesaplari";
    private const string GenelHata = "Numara veya şifre hatalı.";
    private const string YanlisParola = "Yanlis-Parola-123!";

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex BelirtecDeseni();

    private static async Task<HttpClient> GirisAsync(HttpClient istemci, string no)
    {
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    private async Task<HttpClient> YoneticiAsync(string no)
    {
        if (!uygulama.Depo.Var(no)) await uygulama.HesapOlusturAsync(no, Roller.SistemYoneticisi);
        return await GirisAsync(uygulama.CerezliIstemci(), no);
    }

    private static async Task<string> BelirtecAsync(HttpClient istemci)
    {
        var eslesme = BelirtecDeseni().Match(await istemci.GetStringAsync(Adres, Iptal));
        Assert.True(eslesme.Success);
        return WebUtility.HtmlDecode(eslesme.Groups[1].Value);
    }

    private static Task<HttpResponseMessage> GonderAsync(HttpClient istemci, string yol, string kullaniciAdi, string? belirtec)
    {
        var alanlar = new Dictionary<string, string> { ["KullaniciAdi"] = kullaniciAdi };
        if (belirtec is not null) alanlar["__RequestVerificationToken"] = belirtec;
        return istemci.PostAsync($"{Adres}/{yol}", new FormUrlEncodedContent(alanlar), Iptal);
    }

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private static string Konum(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        var konum = yanit.Headers.Location!;
        return konum.IsAbsoluteUri ? konum.PathAndQuery : konum.OriginalString;
    }

    private async Task<Kullanici> KullaniciAsync(string no)
    {
        using var kapsam = uygulama.Services.CreateScope();
        return (await kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>().FindByNameAsync(no))!;
    }

    // Hesap tablosundaki bir satırın HTML'i (satırlar <tr> ile başlar; başlık satırı numarayı içermez).
    private static string Satir(string html, string no)
    {
        var parca = html.Split("<tr>").Single(s => s.Contains($">{no}</td>"));
        return parca[..parca.IndexOf("</tr>", StringComparison.Ordinal)];
    }

    private int DenetimSayisi(IslemTuru tur) => uygulama.Denetim.Girdiler.Count(g => g.Tur == tur);

    // ---- Yetki ve anti-forgery ----

    [Theory]
    [InlineData("51001", Roller.Ogrenci)]
    [InlineData("51002", Roller.KomisyonUyesi)]
    [InlineData("51003", Roller.KomisyonBaskani)]
    [InlineData("51004", Roller.BolumBaskani)]
    public async Task SistemYoneticisiDisindakiRollerKapatamazVeAcamaz(string no, string rol)
    {
        await uygulama.HesapOlusturAsync(no, rol);
        var istemci = await GirisAsync(uygulama.CerezliIstemci(), no);
        await uygulama.HesapOlusturAsync($"{no}9", Roller.KomisyonUyesi);
        var oncekiKapatma = DenetimSayisi(IslemTuru.PersonelHesabiKapatildi);

        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await GonderAsync(istemci, "Kapat", $"{no}9", null)));
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await GonderAsync(istemci, "Ac", $"{no}9", null)));

        Assert.Null((await KullaniciAsync($"{no}9")).LockoutEnd);
        Assert.Equal(oncekiKapatma, DenetimSayisi(IslemTuru.PersonelHesabiKapatildi));
    }

    [Fact]
    public async Task OturumsuzKullaniciKapatamazVeAcamaz()
    {
        await uygulama.HesapOlusturAsync("51010", Roller.KomisyonUyesi);
        var istemci = uygulama.CerezliIstemci();

        Assert.StartsWith("/Hesap/Giris", Konum(await GonderAsync(istemci, "Kapat", "51010", null)));
        Assert.StartsWith("/Hesap/Giris", Konum(await GonderAsync(istemci, "Ac", "51010", null)));
        Assert.Null((await KullaniciAsync("51010")).LockoutEnd);
    }

    [Fact]
    public async Task BelirtecsizVeGecersizBelirtecliKapatmaAcmaReddedilir()
    {
        var yonetici = await YoneticiAsync("51020");
        await uygulama.HesapOlusturAsync("51021", Roller.KomisyonUyesi);
        var oncekiKayit = uygulama.Denetim.Girdiler.Count;

        Assert.Equal(HttpStatusCode.BadRequest, (await GonderAsync(yonetici, "Kapat", "51021", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await GonderAsync(yonetici, "Kapat", "51021", "gecersiz-belirtec")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await GonderAsync(yonetici, "Ac", "51021", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await GonderAsync(yonetici, "Ac", "51021", "gecersiz-belirtec")).StatusCode);

        Assert.Null((await KullaniciAsync("51021")).LockoutEnd);
        Assert.Equal(oncekiKayit, uygulama.Denetim.Girdiler.Count);
    }

    // ---- Kapatma ve açma ----

    [Fact]
    public async Task KapatilanHesapDogruParolaylaBileGirisYapamaz_GenelIletiGorur_AcilincaGirisDoner_DenetimeYazilir()
    {
        var yonetici = await YoneticiAsync("51030");
        var yoneticiId = (await KullaniciAsync("51030")).Id;
        await uygulama.HesapOlusturAsync("51031", Roller.KomisyonUyesi);
        var hedef = await KullaniciAsync("51031");
        var damga = hedef.SecurityStamp;
        var belirtec = await BelirtecAsync(yonetici);

        // Kapatma
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "Kapat", "51031", belirtec)));

        var kapali = await KullaniciAsync("51031");
        Assert.True(kapali.LockoutEnabled);
        Assert.Equal(DateTimeOffset.MaxValue, kapali.LockoutEnd);
        Assert.NotEqual(damga, kapali.SecurityStamp);
        var sayfa = await MetinAsync(await yonetici.GetAsync(Adres, Iptal));
        Assert.Contains("Hesap kapatıldı: 51031.", sayfa);
        var satir = Satir(sayfa, "51031");
        Assert.Contains("Kapalı", satir);
        Assert.Contains("Hesabı aç", satir);
        Assert.DoesNotContain("Hesabı kapat", satir);
        Assert.DoesNotContain("süresiz", satir);

        var kapatma = Assert.Single(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.PersonelHesabiKapatildi && g.AyrintiJson.Contains(hedef.Id));
        Assert.Equal(yoneticiId, kapatma.Aktor.Id);
        Assert.Equal("51030", kapatma.Aktor.Ad);
        Assert.Equal(Roller.SistemYoneticisi, kapatma.Aktor.Rol);
        Assert.Contains("acik", kapatma.AyrintiJson);
        Assert.DoesNotContain("Test 51031", kapatma.AyrintiJson); // kişisel veri yok

        // Kapalı hesap: doğru parola, yanlış parola ve olmayan hesap aynı genel iletiyi alır; oturum açılmaz.
        var dogru = uygulama.CerezliIstemci();
        var dogruYanit = await BellekKimlikUygulamasi.GirisYapAsync(dogru, "51031");
        var yanlisYanit = await BellekKimlikUygulamasi.GirisYapAsync(uygulama.CerezliIstemci(), "51031", YanlisParola);
        var olmayanYanit = await BellekKimlikUygulamasi.GirisYapAsync(uygulama.CerezliIstemci(), "51939", YanlisParola);
        foreach (var yanit in new[] { dogruYanit, yanlisYanit, olmayanYanit })
        {
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            var html = await MetinAsync(yanit);
            Assert.Contains(GenelHata, html);
            Assert.DoesNotContain("15 dakika", html);
            Assert.DoesNotContain("Çok sayıda", html);
        }
        Assert.StartsWith("/Hesap/Giris", Konum(await dogru.GetAsync("/Bolum", Iptal)));

        // Açma
        belirtec = await BelirtecAsync(yonetici);
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "Ac", "51031", belirtec)));

        var acik = await KullaniciAsync("51031");
        Assert.Null(acik.LockoutEnd);
        Assert.Equal(0, acik.AccessFailedCount);
        Assert.Contains("Hesap açıldı: 51031.", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));
        var acma = Assert.Single(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.PersonelHesabiAcildi && g.AyrintiJson.Contains(hedef.Id));
        Assert.Equal(yoneticiId, acma.Aktor.Id);
        Assert.Contains("kapali", acma.AyrintiJson);

        Assert.Equal("/Bolum", Konum(await BellekKimlikUygulamasi.GirisYapAsync(uygulama.CerezliIstemci(), "51031")));
    }

    [Fact]
    public async Task KapatilanHesabinAcikOturumuDuser()
    {
        // Güvenlik damgası kontrol aralığı testte sıfırlanır (üretimde 5 dakika); depo ve denetim kaydı aynı kalır.
        using var klon = uygulama.WithWebHostBuilder(b => b.ConfigureTestServices(servisler =>
            servisler.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromSeconds(-1))));
        HttpClient Yeni() => klon.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        await uygulama.HesapOlusturAsync("51040", Roller.SistemYoneticisi);
        await uygulama.HesapOlusturAsync("51041", Roller.KomisyonUyesi);
        var yonetici = await GirisAsync(Yeni(), "51040");
        var personel = await GirisAsync(Yeni(), "51041");
        Assert.Equal(HttpStatusCode.OK, (await personel.GetAsync("/Bolum", Iptal)).StatusCode);

        var belirtec = await BelirtecAsync(yonetici);
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "Kapat", "51041", belirtec)));

        Assert.StartsWith("/Hesap/Giris", Konum(await personel.GetAsync("/Bolum", Iptal)));
    }

    [Fact]
    public async Task ZatenKapaliVeZatenAcikHesapDegismez_DenetimeYazilmaz()
    {
        var yonetici = await YoneticiAsync("51050");
        await uygulama.HesapOlusturAsync("51051", Roller.BolumBaskani);
        var belirtec = await BelirtecAsync(yonetici);
        var oncekiAcma = DenetimSayisi(IslemTuru.PersonelHesabiAcildi);

        // Zaten açık hesabı açmak.
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "Ac", "51051", belirtec)));
        Assert.Contains("51051 numaralı hesap zaten açık; değişiklik yapılmadı.", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));
        Assert.Equal(oncekiAcma, DenetimSayisi(IslemTuru.PersonelHesabiAcildi));

        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "Kapat", "51051", belirtec)));
        var stamp = (await KullaniciAsync("51051")).SecurityStamp;
        var kapatmaSayisi = DenetimSayisi(IslemTuru.PersonelHesabiKapatildi);

        // Zaten kapalı hesabı yeniden kapatmak: hata iletisi, damga ve denetim kaydı değişmez.
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "Kapat", "51051", belirtec)));
        Assert.Contains("51051 numaralı hesap zaten kapalı; değişiklik yapılmadı.", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));
        Assert.Equal(stamp, (await KullaniciAsync("51051")).SecurityStamp);
        Assert.Equal(kapatmaSayisi, DenetimSayisi(IslemTuru.PersonelHesabiKapatildi));
    }

    [Theory]
    [InlineData("Kapat")]
    [InlineData("Ac")]
    public async Task KendiHesabiOgrenciVeBaskaYoneticiHesabiKapatilipAcilamaz(string eylem)
    {
        var no = eylem == "Kapat" ? "51060" : "51070";
        var yonetici = await YoneticiAsync(no);
        await uygulama.HesapOlusturAsync($"{no}1", Roller.SistemYoneticisi);
        await uygulama.HesapOlusturAsync($"1000{no}", Roller.Ogrenci);
        var belirtec = await BelirtecAsync(yonetici);
        var oncekiKayit = uygulama.Denetim.Girdiler.Count;

        // Kendi hesabı: kendi satırında düğme de yoktur.
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, eylem, no, belirtec)));
        Assert.Contains($"Kendi hesabınız bu ekrandan {(eylem == "Kapat" ? "kapatılamaz" : "açılamaz")}.", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));
        // Başka yönetici ve öğrenci hesabı personel hesabı sayılmaz.
        foreach (var hedef in new[] { $"{no}1", $"1000{no}", "59998" })
        {
            Assert.Equal(Adres, Konum(await GonderAsync(yonetici, eylem, hedef, belirtec)));
            Assert.Contains("personel hesabı yok", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));
        }
        // Boş istek.
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, eylem, " ", belirtec)));
        Assert.Contains("Hesap seçilmelidir.", await MetinAsync(await yonetici.GetAsync(Adres, Iptal)));

        foreach (var ad in new[] { no, $"{no}1", $"1000{no}" }) Assert.Null((await KullaniciAsync(ad)).LockoutEnd);
        Assert.Equal(oncekiKayit, uygulama.Denetim.Girdiler.Count);
    }

    [Fact]
    public async Task EkranDuzenYalnizcaUygunSatirlardaKapatmaAcmaDugmesiGosterir()
    {
        var yonetici = await YoneticiAsync("51080");
        await uygulama.HesapOlusturAsync("51081", Roller.KomisyonUyesi);
        await uygulama.HesapOlusturAsync("51082", Roller.SistemYoneticisi);

        var html = await MetinAsync(await yonetici.GetAsync(Adres, Iptal));

        Assert.Contains("51081 numaralı hesabı kapat", html);
        Assert.DoesNotContain("51080 numaralı hesabı kapat", html); // kendi satırı
        Assert.DoesNotContain("51082 numaralı hesabı kapat", html); // başka yönetici
        Assert.Contains("Etkin", Satir(html, "51081"));
    }

    // ---- Geçici (yanlış parola) kilidi ile yönetici kapatmasının ayrımı ----

    [Fact]
    public async Task GeciciKilitKapaliOlarakGosterilmez_KilidiKaldirAcarVeIletiGecici()
    {
        var yonetici = await YoneticiAsync("51090");
        await uygulama.HesapOlusturAsync("51091", Roller.KomisyonUyesi);
        var hedef = await KullaniciAsync("51091");
        using (var kapsam = uygulama.Services.CreateScope())
        {
            var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
            await kullanicilar.SetLockoutEndDateAsync(hedef, DateTimeOffset.UtcNow.AddMinutes(10));
            await kullanicilar.AccessFailedAsync(hedef);
        }

        // Giriş iletisi geçici kilidi anlatır (kapalı hesaptan farklı).
        Assert.Contains("15 dakika", await MetinAsync(await BellekKimlikUygulamasi.GirisYapAsync(uygulama.CerezliIstemci(), "51091", YanlisParola)));

        var satir = Satir(await MetinAsync(await yonetici.GetAsync(Adres, Iptal)), "51091");
        Assert.Contains("Kilitli (", satir);
        Assert.Contains("tarihine kadar", satir);
        Assert.DoesNotContain("Kapalı", satir);
        Assert.Contains("Kilidi kaldır", satir);
        Assert.DoesNotContain("Hesabı kapat", satir);

        var belirtec = await BelirtecAsync(yonetici);
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "Ac", "51091", belirtec)));

        var acik = await KullaniciAsync("51091");
        Assert.Null(acik.LockoutEnd);
        Assert.Equal(0, acik.AccessFailedCount);
        var kayit = Assert.Single(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.PersonelHesabiAcildi && g.AyrintiJson.Contains(hedef.Id));
        Assert.Contains("geciciKilit", kayit.AyrintiJson);
        Assert.Equal("/Bolum", Konum(await BellekKimlikUygulamasi.GirisYapAsync(uygulama.CerezliIstemci(), "51091")));
    }

    // ---- Parola yenileme kilidi kaldırmaz ----

    [Fact]
    public async Task ParolaYenilemeKapaliHesabiAcmaz()
    {
        // SifreYenilemeServisi.TamamlaAsync yalnızca ResetPasswordAsync ve ResetAccessFailedCountAsync çağırır; kilit
        // bitişine dokunmaz (servis veritabanı gerektirdiğinden aynı Identity çağrıları burada doğrudan yapılır).
        await uygulama.HesapOlusturAsync("51100", Roller.KomisyonUyesi);
        const string yeniParola = "Yenilenen-Parola-7731!";
        var yonetici = await YoneticiAsync("51101");
        Assert.Equal(Adres, Konum(await GonderAsync(yonetici, "Kapat", "51100", await BelirtecAsync(yonetici))));

        using (var kapsam = uygulama.Services.CreateScope())
        {
            var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
            var hesap = (await kullanicilar.FindByNameAsync("51100"))!;
            var kod = await kullanicilar.GeneratePasswordResetTokenAsync(hesap);
            Assert.True((await kullanicilar.ResetPasswordAsync(hesap, kod, yeniParola)).Succeeded);
            Assert.True((await kullanicilar.ResetAccessFailedCountAsync(hesap)).Succeeded);
        }

        Assert.Equal(DateTimeOffset.MaxValue, (await KullaniciAsync("51100")).LockoutEnd);
        var istemci = uygulama.CerezliIstemci();
        var yanit = await BellekKimlikUygulamasi.GirisYapAsync(istemci, "51100", yeniParola);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Contains(GenelHata, await MetinAsync(yanit));
        Assert.StartsWith("/Hesap/Giris", Konum(await istemci.GetAsync("/Bolum", Iptal)));
    }
}
