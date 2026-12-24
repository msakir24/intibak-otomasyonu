using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.YazOkulu;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.YazOkulu;

/// <summary>
/// Yaz okulu sayfaları uçtan uca: gerçek giriş, politikalar, kayda dayalı yetki, anti-forgery ve görünümler; okuma sahte
/// veriden gelir. SQL Server'a bağlanılmaz: veritabanına yazan başarılı akışlar burada denenmez (SqlYazOkuluAkisTestleri).
/// </summary>
public class YazOkuluEkranTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private static readonly short BuYil = (short)DateTime.Now.Year;

    // ---- Kurulum ----

    private WebApplicationFactory<Program> Uygulama(SahteYazOkuluVerisi veri, bool etkin = true) => uygulama.WithWebHostBuilder(b =>
    {
        b.UseSetting(YazOkuluModulu.EtkinlikAnahtari, etkin ? "true" : "false");
        b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IYazOkuluVerisi>(veri);
            s.AddSingleton<OgrenciIletiKaynagi>(_ => (_, _) => Task.FromResult<BasvuruAlindiIletisi?>(null));
        });
    });

    private async Task<HttpClient> GirisAsync(WebApplicationFactory<Program> u, string no, string rol)
    {
        if (!uygulama.Depo.Var(no)) await uygulama.HesapOlusturAsync(no, rol);
        var istemci = Istemci(u);
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    private static HttpClient Istemci(WebApplicationFactory<Program> u) => u.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost"),
    });

    /// <summary>Giriş yapmış öğrenci ve kendisine ait başvuru.</summary>
    private async Task<HttpClient> OgrenciAsync(SahteYazOkuluVerisi veri, string no, bool etkin = true)
    {
        var istemci = await GirisAsync(Uygulama(veri, etkin), no, Roller.Ogrenci);
        if (veri.Basvuru is { } b) b.OgrenciKullaniciId = uygulama.Depo.KimlikBul(no)!;
        return istemci;
    }

    private static async Task<string> SayfaAsync(HttpClient istemci, string adres)
    {
        using var yanit = await istemci.GetAsync(adres, Iptal);
        Assert.True(yanit.StatusCode == HttpStatusCode.OK, $"{adres}: {(int)yanit.StatusCode} {yanit.Headers.Location}");
        Assert.True(yanit.Headers.CacheControl?.NoStore, adres);
        return WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));
    }

    private static async Task<HttpResponseMessage> GonderAsync(HttpClient istemci, string formSayfasi, string adres, params (string Ad, string Deger)[] alanlar)
    {
        var html = await istemci.GetStringAsync(formSayfasi, Iptal);
        return await istemci.PostAsync(adres, new FormUrlEncodedContent(
            alanlar.Append(("__RequestVerificationToken", Belirtec(html))).Select(a => KeyValuePair.Create(a.Item1, a.Item2))), Iptal);
    }

    private static string Belirtec(string html) => WebUtility.HtmlDecode(
        Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value);

    private static async Task<string> FormSayfasiAsync(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        return WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));
    }

    private static string Konum(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        var adres = yanit.Headers.Location!;
        return adres.IsAbsoluteUri ? adres.PathAndQuery : adres.OriginalString;
    }

    private static void SatirIciBetikYok(string html)
    {
        Assert.DoesNotMatch(new Regex("<[^>]+\\son[a-z]+=", RegexOptions.IgnoreCase), html);
        Assert.DoesNotMatch(new Regex("<[^>]+\\sstyle=", RegexOptions.IgnoreCase), html);
    }

    public static readonly TheoryData<string> OgrenciSayfalari =
    [
        "/Ogrenci/YazOkulu", "/Ogrenci/YazOkulu/Duzenle/7", "/Ogrenci/YazOkulu/Dersler/7", "/Ogrenci/YazOkulu/Kart/7", "/Ogrenci/YazOkulu/Kart/7?kartId=1",
        "/Ogrenci/YazOkulu/Gonder/7", "/Ogrenci/YazOkulu/Sonuc/7", "/Ogrenci/YazOkulu/Belge/7?belgeId=1",
    ];

    public static readonly TheoryData<string> PanelSayfalari =
    [
        "/Bolum/YazOkulu", "/Bolum/YazOkulu/Basvurular?donem=1", "/Bolum/YazOkulu/Ayrinti/7", "/Bolum/YazOkulu/Belge/7?belgeId=1",
        "/Bolum/YazOkulu/SonucListesi?donem=1", "/Bolum/YazOkuluVerileri/TabanPuanlari", "/Bolum/YazOkuluVerileri/DersDurumlari",
    ];

    private static readonly string[] KomisyonPostlari =
    [
        "/Bolum/YazOkulu/GorusKaydet/7", "/Bolum/YazOkulu/YenidenAc/7", "/Bolum/YazOkuluVerileri/TabanPuaniYukle", "/Bolum/YazOkuluVerileri/DersDurumlariKaydet",
    ];

    private static readonly string[] BaskanPostlari =
        ["/Bolum/YazOkulu/DonemAc", "/Bolum/YazOkulu/DonemKapat/1", "/Bolum/YazOkulu/Yayinla/1", "/Bolum/YazOkulu/EpostaGonder/1"];

    private static readonly string[] OgrenciPostlari =
    [
        "/Ogrenci/YazOkulu/Yeni", "/Ogrenci/YazOkulu/Duzenle/7", "/Ogrenci/YazOkulu/BelgeYukle/7", "/Ogrenci/YazOkulu/BelgeSil/7?belgeId=1",
        "/Ogrenci/YazOkulu/Kart/7", "/Ogrenci/YazOkulu/KartSil/7?kartId=1", "/Ogrenci/YazOkulu/Gonder/7", "/Ogrenci/YazOkulu/Sil/7",
    ];

    // ---- Modül kapalı ----

    [Fact]
    public async Task ModulKapaliykenOgrenciSayfalariBulunamaz_MenuBugunkuGibiKalir()
    {
        var veri = new SahteYazOkuluVerisi { Basvuru = YazOkuluTestVerisi.Taslak(YazOkuluTestVerisi.Kart()) };
        using var istemci = await OgrenciAsync(veri, "100000301", etkin: false);

        foreach (var adres in OgrenciSayfalari)
        {
            using var yanit = await istemci.GetAsync((string)adres, Iptal);
            Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        }
        using var giris = await istemci.GetAsync("/Ogrenci/Basvurularim/YazOkulu", Iptal);
        Assert.Equal(HttpStatusCode.OK, giris.StatusCode);
        Assert.Contains("Yaz okulu başvurusu henüz açık değil", WebUtility.HtmlDecode(await giris.Content.ReadAsStringAsync(Iptal)));
        Assert.Equal(0, veri.CagriSayisi);
    }

    [Fact]
    public async Task ModulKapaliykenPanelSayfalariBulunamazVeMenudeGorunmez()
    {
        var veri = new SahteYazOkuluVerisi { Basvuru = Gonderilmis() };
        using var istemci = await GirisAsync(Uygulama(veri, etkin: false), "42001", Roller.KomisyonBaskani);

        foreach (var adres in PanelSayfalari)
        {
            using var yanit = await istemci.GetAsync((string)adres, Iptal);
            Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        }
        var menu = WebUtility.HtmlDecode(await istemci.GetStringAsync("/Bolum/Basvurular?donem=1", Iptal));
        Assert.DoesNotContain("Yaz okulu", menu);
        // Yazma adresleri de: geçerli belirteçle bile 404.
        foreach (var adres in KomisyonPostlari.Concat(BaskanPostlari))
        {
            using var yanit = await GonderAsync(istemci, "/Bolum/Basvurular?donem=1", adres);
            Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        }
        Assert.Equal(0, veri.CagriSayisi);
    }

    [Fact]
    public async Task ModulAcikkenMenuBaglantilariGercekSayfayaGider()
    {
        var veri = new SahteYazOkuluVerisi();
        using var ogrenci = await OgrenciAsync(veri, "100000302");
        using var yanit = await ogrenci.GetAsync("/Ogrenci/Basvurularim/YazOkulu", Iptal);
        Assert.Equal("/Ogrenci/YazOkulu", Konum(yanit));

        using var uye = await GirisAsync(Uygulama(veri), "42002", Roller.KomisyonUyesi);
        Assert.Contains("href=\"/Bolum/YazOkulu\">Yaz okulu</a>", WebUtility.HtmlDecode(await uye.GetStringAsync("/Bolum/Basvurular?donem=1", Iptal)));
        Assert.Contains("aria-current=\"page\" href=\"/Bolum/YazOkulu\">Yaz okulu</a>", await SayfaAsync(uye, "/Bolum/YazOkuluVerileri/TabanPuanlari"));
    }

    // ---- Erişim ----

    [Fact]
    public async Task OturumsuzKullaniciGiriseYonlendirilir()
    {
        using var istemci = Istemci(Uygulama(new SahteYazOkuluVerisi()));
        foreach (var adres in OgrenciSayfalari.Concat(PanelSayfalari))
        {
            using var yanit = await istemci.GetAsync((string)adres, Iptal);
            Assert.StartsWith("/Hesap/Giris", Konum(yanit));
        }
    }

    [Fact]
    public async Task OgrenciPaneleVePersonelOgrenciSayfasinaGiremez()
    {
        var u = Uygulama(new SahteYazOkuluVerisi { Basvuru = Gonderilmis() });
        using var ogrenci = await GirisAsync(u, "100000303", Roller.Ogrenci);
        using var baskan = await GirisAsync(u, "42003", Roller.KomisyonBaskani);
        using var yonetici = await GirisAsync(u, "42004", Roller.SistemYoneticisi);

        foreach (var (istemci, adresler) in new[] { (ogrenci, PanelSayfalari), (yonetici, PanelSayfalari), (baskan, OgrenciSayfalari) })
            foreach (var adres in adresler) await ErisemezAsync(istemci.GetAsync((string)adres, Iptal));
        foreach (var adres in KomisyonPostlari.Concat(BaskanPostlari)) await ErisemezAsync(ogrenci.PostAsync(adres, new FormUrlEncodedContent([]), Iptal));
        foreach (var adres in OgrenciPostlari) await ErisemezAsync(baskan.PostAsync(adres, new FormUrlEncodedContent([]), Iptal));
    }

    [Fact]
    public async Task BolumBaskaniYalnizcaOkur_UyeDonemYonetemez()
    {
        var u = Uygulama(new SahteYazOkuluVerisi { Basvuru = Gonderilmis() });
        using var bolumBaskani = await GirisAsync(u, "42005", Roller.BolumBaskani);
        using var uye = await GirisAsync(u, "42006", Roller.KomisyonUyesi);

        foreach (var adres in KomisyonPostlari.Concat(BaskanPostlari)) await ErisemezAsync(bolumBaskani.PostAsync(adres, new FormUrlEncodedContent([]), Iptal));
        foreach (var adres in BaskanPostlari) await ErisemezAsync(uye.PostAsync(adres, new FormUrlEncodedContent([]), Iptal));

        var ayrinti = await SayfaAsync(bolumBaskani, "/Bolum/YazOkulu/Ayrinti/7");
        Assert.DoesNotContain("<textarea", ayrinti);
        Assert.DoesNotContain("GorusKaydet", ayrinti);
        Assert.DoesNotContain("TabanPuaniYukle", await SayfaAsync(bolumBaskani, "/Bolum/YazOkuluVerileri/TabanPuanlari"));
        Assert.DoesNotContain("<select class=\"yzo-ders-durumu\"", await SayfaAsync(bolumBaskani, "/Bolum/YazOkuluVerileri/DersDurumlari"));
        foreach (var istemci in new[] { bolumBaskani, uye })
        {
            var donemler = await SayfaAsync(istemci, "/Bolum/YazOkulu");
            foreach (var eylem in new[] { "DonemAc", "DonemKapat", "Yayinla", "EpostaGonder" }) Assert.DoesNotContain($"/{eylem}", donemler);
        }
    }

    private static async Task ErisemezAsync(Task<HttpResponseMessage> istek)
    {
        using var yanit = await istek;
        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(yanit));
    }

    [Fact]
    public async Task AntiForgeryBelirteciOlmayanPostReddedilir()
    {
        var veri = new SahteYazOkuluVerisi { Basvuru = Gonderilmis() };
        var u = Uygulama(veri);
        using var baskan = await GirisAsync(u, "42007", Roller.KomisyonBaskani);
        using var ogrenci = await GirisAsync(u, "100000304", Roller.Ogrenci);
        var once = veri.CagriSayisi;

        foreach (var (istemci, adres) in KomisyonPostlari.Concat(BaskanPostlari).Select(a => (baskan, a)).Concat(OgrenciPostlari.Select(a => (ogrenci, a))))
        {
            using var yanit = await istemci.PostAsync(adres, new FormUrlEncodedContent([]), Iptal);
            Assert.True(yanit.StatusCode == HttpStatusCode.BadRequest, $"{adres}: {(int)yanit.StatusCode}");
        }
        Assert.Equal(once, veri.CagriSayisi);
    }

    [Fact]
    public async Task OgrenciBaskasininBasvurusunaErisemez()
    {
        var veri = new SahteYazOkuluVerisi { Basvuru = YazOkuluTestVerisi.Taslak(YazOkuluTestVerisi.Kart()) }; // sahibi "ogrenci-1"
        using var istemci = await GirisAsync(Uygulama(veri), "100000305", Roller.Ogrenci);

        foreach (string adres in OgrenciSayfalari.Skip(1))
        {
            using var yanit = await istemci.GetAsync(adres, Iptal);
            Assert.True(yanit.StatusCode == HttpStatusCode.NotFound, $"{adres}: {(int)yanit.StatusCode}");
        }
        foreach (var adres in OgrenciPostlari.Skip(1))
        {
            using var yanit = await GonderAsync(istemci, "/Ogrenci/YazOkulu", adres, ("onay", "true"));
            Assert.True(yanit.StatusCode == HttpStatusCode.NotFound, $"{adres}: {(int)yanit.StatusCode}");
        }
    }

    [Fact]
    public async Task TaslakVeOlmayanBasvuruPaneldeBulunamaz()
    {
        var veri = new SahteYazOkuluVerisi { Basvuru = YazOkuluTestVerisi.Taslak(YazOkuluTestVerisi.Kart()) };
        using var istemci = await GirisAsync(Uygulama(veri), "42008", Roller.KomisyonBaskani);

        foreach (var adres in new[] { "/Bolum/YazOkulu/Ayrinti/7", "/Bolum/YazOkulu/Ayrinti/99", "/Bolum/YazOkulu/Belge/7?belgeId=1", "/Bolum/YazOkulu/Basvurular?donem=99" })
        {
            using var yanit = await istemci.GetAsync(adres, Iptal);
            Assert.True(yanit.StatusCode == HttpStatusCode.NotFound, adres);
        }
        using var yaz = await GonderAsync(istemci, "/Bolum/YazOkulu", "/Bolum/YazOkulu/GorusKaydet/7");
        Assert.Equal(HttpStatusCode.NotFound, yaz.StatusCode);
    }

    // ---- Öğrenci sayfaları ----

    [Fact]
    public async Task OgrenciTaslakSayfalariAcilir()
    {
        var kart = YazOkuluTestVerisi.Kart(kredi: 2m); // yerel kredi düşük: uyuşmazlık
        kart.TakvimBaglantisi = "javascript:alert(1)";
        kart.IcerikBaglantisi = "https://ornek.invalid/icerik";
        var veri = new SahteYazOkuluVerisi { Basvuru = YazOkuluTestVerisi.Taslak(kart) };
        using var istemci = await OgrenciAsync(veri, "100000306");

        var ana = await SayfaAsync(istemci, "/Ogrenci/YazOkulu");
        Assert.Contains("Y-2027-00001", ana);
        Assert.Contains("Taslağa devam et", ana);
        Assert.DoesNotContain("Taslağı oluştur", ana); // dönemde başvurusu var

        var genel = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Duzenle/7");
        Assert.Contains("Veri yok", genel);
        Assert.DoesNotContain("GANO", genel);
        Assert.DoesNotContain("name=\"Form.TabanPuan", genel);

        var dersler = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Dersler/7");
        Assert.Contains("SNT001 Sentetik Ders 1", dersler);
        Assert.Contains("Uyuşmazlık var", dersler);
        Assert.Contains("öğrenci beyanı", dersler);
        Assert.Contains(YazOkuluMetinleri.TalepBilgisi, dersler);
        Assert.Contains("href=\"https://ornek.invalid/icerik\"", dersler);
        Assert.DoesNotContain("javascript:", dersler);

        var form = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Kart/7?kartId=1");
        Assert.Contains("Dersi düzenle", form);
        Assert.Contains("value=\"KRS1\"", form);
        Assert.DoesNotContain("puan\" name", form, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Ders ekle", await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Kart/7"));

        var gonder = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Gonder/7");
        Assert.Contains("Başvuruyu gönder", gonder);
        Assert.Contains("transkript.pdf", gonder);

        using var taslakSonucu = await istemci.GetAsync("/Ogrenci/YazOkulu/Sonuc/7", Iptal);
        Assert.Equal("/Ogrenci/YazOkulu/Duzenle/7", Konum(taslakSonucu));
        foreach (var html in new[] { ana, genel, dersler, form, gonder }) SatirIciBetikYok(html);
    }

    [Theory]
    [InlineData(false, "100000320")]
    [InlineData(true, "100000321")]
    public async Task DonemKapaliVeyaYayinlanmisTaslakSaltOkunur(bool yayinlandi, string no)
    {
        var veri = new SahteYazOkuluVerisi { AcikDonem = null, Basvuru = YazOkuluTestVerisi.Taslak(YazOkuluTestVerisi.Kart()) };
        var donem = veri.Basvuru.Donem;
        using var istemci = await OgrenciAsync(veri, no);
        // Anti-forgery belirteci için dönem açıkken bir form sayfası alınır.
        var acikHali = await istemci.GetStringAsync("/Ogrenci/YazOkulu/Duzenle/7", Iptal);
        donem.Acik = false;
        if (yayinlandi) donem.SonucYayinlanmaZamani = new DateTime(2027, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        var neden = YazOkuluFormKurallari.DonemEngeli(donem)!;

        var genel = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Duzenle/7");
        Assert.Contains(neden, genel);
        Assert.Equal(3, Regex.Matches(genel, "<fieldset class=\"yzo-grup\" disabled=\"disabled\">").Count);
        Assert.DoesNotContain("Taslağı kaydet", genel);
        Assert.DoesNotContain("BelgeYukle", genel);
        Assert.DoesNotContain("BelgeSil", genel);
        Assert.Contains("transkript.pdf", genel);
        Assert.Contains("Taslağı sil", genel);

        var dersler = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Dersler/7");
        Assert.Contains(neden, dersler);
        Assert.Contains("SNT001 Sentetik Ders 1", dersler);
        Assert.DoesNotContain("Ders ekle", dersler);
        Assert.DoesNotContain("KartSil", dersler);
        Assert.DoesNotContain("kartId=", dersler);
        Assert.DoesNotContain("BelgeYukle", dersler);

        var gonder = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Gonder/7");
        Assert.Contains(neden, gonder);
        Assert.DoesNotContain("Başvuruyu gönder", gonder);

        foreach (var kartAdresi in new[] { "/Ogrenci/YazOkulu/Kart/7", "/Ogrenci/YazOkulu/Kart/7?kartId=1" })
        {
            using var yanit = await istemci.GetAsync(kartAdresi, Iptal);
            Assert.Equal("/Ogrenci/YazOkulu/Dersler/7", Konum(yanit));
        }

        // Yazma istekleri servise ulaşmadan salt okunur sayfaya döner (servis burada veritabanı isterdi).
        var belirtec = Belirtec(acikHali);
        foreach (var (adres, hedef) in new[]
                 {
                     ("/Ogrenci/YazOkulu/Duzenle/7", "Duzenle"), ("/Ogrenci/YazOkulu/BelgeYukle/7?tur=1", "Duzenle"),
                     ("/Ogrenci/YazOkulu/BelgeSil/7?belgeId=1", "Duzenle"), ("/Ogrenci/YazOkulu/Kart/7", "Dersler"),
                     ("/Ogrenci/YazOkulu/KartSil/7?kartId=1", "Dersler"), ("/Ogrenci/YazOkulu/Gonder/7", "Gonder"),
                 })
        {
            using var yanit = await istemci.PostAsync(adres,
                new FormUrlEncodedContent([KeyValuePair.Create("__RequestVerificationToken", belirtec)]), Iptal);
            Assert.Equal($"/Ogrenci/YazOkulu/{hedef}/7", Konum(yanit));
        }
        Assert.Single(veri.Basvuru.Kartlar);
        Assert.Single(veri.Basvuru.Belgeler);
    }

    [Fact]
    public async Task DonemKapaliykenYeniBasvuruDugmesiYok_AcikkenProfilSarti()
    {
        var veri = new SahteYazOkuluVerisi { AcikDonem = null };
        using var istemci = await OgrenciAsync(veri, "100000307");
        var kapali = await SayfaAsync(istemci, "/Ogrenci/YazOkulu");
        Assert.Contains("başvuru dönemi şu an açık değil", kapali);
        Assert.DoesNotContain("Taslağı oluştur", kapali);

        veri.AcikDonem = new YazOkuluDonemi { Id = 1, Yil = 2027, Acik = true };
        Assert.Contains("Taslağı oluştur", await SayfaAsync(istemci, "/Ogrenci/YazOkulu"));

        veri.ProfilVar = false;
        Assert.Contains("Profilime git", await SayfaAsync(istemci, "/Ogrenci/YazOkulu"));
        using var yanit = await GonderAsync(istemci, "/Ogrenci/YazOkulu", "/Ogrenci/YazOkulu/Yeni");
        Assert.Equal("/Ogrenci/YazOkulu", Konum(yanit));
        Assert.Contains("Önce profilinizi doldurun.", await SayfaAsync(istemci, "/Ogrenci/YazOkulu"));
    }

    [Fact]
    public async Task EksikGonderimdeGonderDugmesiYerineEksiklerGosterilir_OnaysizGonderilmez()
    {
        var veri = new SahteYazOkuluVerisi { Basvuru = YazOkuluTestVerisi.Taslak(YazOkuluTestVerisi.Kart()) };
        using var istemci = await OgrenciAsync(veri, "100000308");

        using var onaysiz = await GonderAsync(istemci, "/Ogrenci/YazOkulu/Gonder/7", "/Ogrenci/YazOkulu/Gonder/7");
        Assert.Contains("Göndermek için bilgilerin doğruluğunu onaylayın.", await FormSayfasiAsync(onaysiz));

        veri.Eksikler = ["Sentetik eksik."];
        var html = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Gonder/7");
        Assert.Contains("Sentetik eksik.", html);
        Assert.DoesNotContain("Başvuruyu gönder", html);
    }

    [Fact]
    public async Task GecersizGirdiKaydedilmezVeGirilenlerKorunur()
    {
        var veri = new SahteYazOkuluVerisi { Basvuru = YazOkuluTestVerisi.Taslak(YazOkuluTestVerisi.Kart()) };
        using var istemci = await OgrenciAsync(veri, "100000309");

        using var genel = await GonderAsync(istemci, "/Ogrenci/YazOkulu/Duzenle/7", "/Ogrenci/YazOkulu/Duzenle/7", ("Form.StajDurumu", "1"), ("Form.OncekiKredi", "abc"));
        var genelHtml = await FormSayfasiAsync(genel);
        Assert.Contains("value=\"abc\"", genelHtml);
        Assert.Matches("alan-hata field-validation-error\"[^>]*data-valmsg-for=\"Form.OncekiKredi\"|data-valmsg-for=\"Form.OncekiKredi\"[^>]*>[^<]+<", genelHtml);

        using var kart = await GonderAsync(istemci, "/Ogrenci/YazOkulu/Kart/7", "/Ogrenci/YazOkulu/Kart/7", ("Form.KarsiDersKodu", "GIRILEN-KOD"), ("Form.YerelKredi", "3,555"));
        var kartHtml = await FormSayfasiAsync(kart);
        Assert.Contains("Bölüm dersini seçin.", kartHtml);
        Assert.Contains("Ders durumunu seçin.", kartHtml);
        Assert.Contains("value=\"GIRILEN-KOD\"", kartHtml);

        using var silme = await GonderAsync(istemci, "/Ogrenci/YazOkulu/Duzenle/7", "/Ogrenci/YazOkulu/Sil/7");
        Assert.Equal("/Ogrenci/YazOkulu/Duzenle/7", Konum(silme));
        Assert.Contains("Taslağı silmek için onay kutusunu işaretleyin.", await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Duzenle/7"));

        using var belge = await GonderAsync(istemci, "/Ogrenci/YazOkulu/Duzenle/7", "/Ogrenci/YazOkulu/BelgeYukle/7", ("tur", "1"));
        Assert.Equal(HttpStatusCode.Redirect, belge.StatusCode);
    }

    [Fact]
    public async Task ProgramAramasiKaydetmedenSonuclariGosterir()
    {
        var veri = new SahteYazOkuluVerisi
        {
            Basvuru = YazOkuluTestVerisi.Taslak(YazOkuluTestVerisi.Kart()),
            Programlar = [new OsymProgramSecenegi(55, 2023, "SENTETIK-55", "Aranan Üniversite", null, "Aranan Program", OsymOgretimTuru.Normal, OsymBursDurumu.Burssuz)],
        };
        using var istemci = await OgrenciAsync(veri, "100000310");

        using var yanit = await GonderAsync(istemci, "/Ogrenci/YazOkulu/Kart/7", "/Ogrenci/YazOkulu/Kart/7",
            ("Form.Arama", "aranan"), ("Form.KarsiDersAdi", "Yazılan ders"), ("ara", "true"));

        var html = await FormSayfasiAsync(yanit);
        Assert.Contains("Aranan Üniversite · Aranan Program", html);
        Assert.Contains("1 program bulundu.", html);
        Assert.Contains("value=\"Yazılan ders\"", html);
        Assert.DoesNotContain("Bölüm dersini seçin.", html);
    }

    [Fact]
    public async Task GonderilmisBasvuruSaltOkunur_SonucYalnizcaYayindanSonraGorunur()
    {
        var kart = YazOkuluTestVerisi.Kart();
        kart.Gorus = YazOkuluGorusu.UygunDegil;
        kart.Gerekce = "Sentetik gerekçe metni";
        var b = Gonderilmis(kart);
        b.Durum = YazOkuluBasvuruDurumu.GorusTamamlandi;
        using var istemci = await OgrenciAsync(new SahteYazOkuluVerisi { Basvuru = b }, "100000311");

        foreach (var adres in new[] { "Duzenle/7", "Dersler/7", "Kart/7", "Gonder/7" })
        {
            using var yanit = await istemci.GetAsync($"/Ogrenci/YazOkulu/{adres}", Iptal);
            Assert.Equal("/Ogrenci/YazOkulu/Sonuc/7", Konum(yanit));
        }

        var once = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Sonuc/7");
        Assert.Contains("Komisyon ön değerlendirmesi sürüyor", once);
        Assert.DoesNotContain("Sentetik gerekçe metni", once);
        Assert.DoesNotContain("Komisyon görüşü", once);
        Assert.DoesNotContain("<textarea", once);

        b.Donem.Acik = false;
        b.Donem.SonucYayinlanmaZamani = new DateTime(2027, 6, 20, 9, 0, 0, DateTimeKind.Utc);
        var sonra = await SayfaAsync(istemci, "/Ogrenci/YazOkulu/Sonuc/7");
        Assert.Contains("Sentetik gerekçe metni", sonra);
        Assert.Contains("<strong>Uygun değil</strong>", sonra);
        Assert.Contains(YazOkuluMetinleri.OnDegerlendirmeNotu, sonra);
        SatirIciBetikYok(sonra);
    }

    // ---- Komisyon sayfaları ----

    [Fact]
    public async Task DonemlerSayfasiDurumaGoreIslemGosterir()
    {
        var veri = new SahteYazOkuluVerisi
        {
            Donemler =
            [
                Donem(3, BuYil, acik: true, bekleyen: 2, tamamlanan: 1),
                Donem(2, (short)(BuYil - 1), acik: false, tamamlanan: 4),
                Donem(1, (short)(BuYil - 2), acik: false, tamamlanan: 5, yayinlandi: true, epostasiGitmeyen: 2),
            ],
        };
        using var istemci = await GirisAsync(Uygulama(veri), "42009", Roller.KomisyonBaskani);

        var html = await SayfaAsync(istemci, "/Bolum/YazOkulu");
        Assert.DoesNotContain("/Bolum/YazOkulu/DonemAc", html); // açık dönem varken yenisi açılamaz
        Assert.Contains("/Bolum/YazOkulu/DonemKapat/3", html);
        Assert.DoesNotContain("/Bolum/YazOkulu/Yayinla/3", html);
        Assert.Contains("2 başvurunun değerlendirmesi tamamlanmamış.", html);
        Assert.Contains("/Bolum/YazOkulu/Yayinla/2", html);
        Assert.Contains("Yayın geri alınamaz", html);
        Assert.DoesNotContain("SonucListesi?donem=2", html);
        Assert.Contains("SonucListesi?donem=1", html);
        Assert.Contains(YazOkuluMetinleri.TaslakBicim, html);
        Assert.Contains("/Bolum/YazOkulu/EpostaGonder/1", html);
        SatirIciBetikYok(html);

        using var onaysiz = await GonderAsync(istemci, "/Bolum/YazOkulu", "/Bolum/YazOkulu/Yayinla/2");
        Assert.Equal("/Bolum/YazOkulu", Konum(onaysiz));
        Assert.Contains("onay kutusunu işaretleyin", await SayfaAsync(istemci, "/Bolum/YazOkulu"));

        veri.Donemler = [];
        var bos = await SayfaAsync(istemci, "/Bolum/YazOkulu");
        Assert.Contains($"<option value=\"{BuYil}\">", bos);
        Assert.Contains($"<option value=\"{BuYil + 1}\">", bos);
    }

    [Fact]
    public async Task BasvuruListesiVeAyrintiAcilir()
    {
        var kart = YazOkuluTestVerisi.Kart(kredi: 2m);
        var veri = new SahteYazOkuluVerisi
        {
            Basvuru = Gonderilmis(kart, YazOkuluTestVerisi.Kart(2)),
            Donemler = [Donem(1, 2027, acik: false, yayinlandi: true, tamamlanan: 1)],
            Liste = [new YazOkuluListeSatiri(7, "Y-2027-00001", "231201001", "Sentetik Öğrenci", YazOkuluBasvuruDurumu.Gonderildi, DateTime.UtcNow, 2, 1, null, "Sentetik neden.")],
        };
        using var istemci = await GirisAsync(Uygulama(veri), "42010", Roller.KomisyonUyesi);

        var liste = await SayfaAsync(istemci, "/Bolum/YazOkulu/Basvurular?donem=1");
        Assert.Contains("href=\"/Bolum/YazOkulu/Ayrinti/7\"", liste);
        Assert.Contains("İnceleniyor", liste);
        Assert.Contains("1 / 2", liste);
        Assert.Contains("Sentetik neden.", liste);

        var ayrinti = await SayfaAsync(istemci, "/Bolum/YazOkulu/Ayrinti/7");
        Assert.Contains("name=\"Kartlar[0].KartId\" value=\"1\"", ayrinti);
        Assert.Contains("name=\"Kartlar[1].KartId\" value=\"2\"", ayrinti);
        Assert.Contains($"name=\"SurumDamgasi\" value=\"{Surum}\"", ayrinti);
        Assert.Contains("Ön kontrolden önerilen gerekçe:", ayrinti);
        Assert.Matches("data-oneri=\"[^\"]+\"></textarea>", ayrinti); // öneri alana kendiliğinden yazılmaz
        Assert.Contains(YazOkuluMetinleri.IcerikHatirlatmasi, ayrinti);
        Assert.Contains("href=\"/Bolum/YazOkulu/Belge/7?belgeId=1\"", ayrinti);
        Assert.Contains("/js/yaz-gorus.js", ayrinti);
        SatirIciBetikYok(ayrinti);
    }

    [Fact]
    public async Task KuralaUymayanGorusKaydedilmezVeGirilenlerKorunur()
    {
        var veri = new SahteYazOkuluVerisi { Basvuru = Gonderilmis(YazOkuluTestVerisi.Kart(), YazOkuluTestVerisi.Kart(2)) };
        using var istemci = await GirisAsync(Uygulama(veri), "42011", Roller.KomisyonUyesi);
        const string ayrinti = "/Bolum/YazOkulu/Ayrinti/7", kaydet = "/Bolum/YazOkulu/GorusKaydet/7";

        using var yanit = await GonderAsync(istemci, ayrinti, kaydet, ("SurumDamgasi", Surum),
            ("Kartlar[0].KartId", "1"), ("Kartlar[0].Gorus", "UygunDegil"), ("Kartlar[0].Gerekce", " "),
            ("Kartlar[1].KartId", "2"), ("Kartlar[1].Gorus", "Uygun"), ("Kartlar[1].Gerekce", "Yazılan metin"));
        var html = await FormSayfasiAsync(yanit);
        Assert.Contains("SNT001: “Uygun değil” görüşü için gerekçe girin.", html);
        Assert.Contains("SNT002: “Uygun” görüşü için içerik eşdeğerliğinin değerlendirildiğini işaretleyin.", html);
        Assert.Contains(">Yazılan metin</textarea>", html);
        Assert.Contains("<option value=\"UygunDegil\" selected=\"selected\">", html);

        // Başka başvurunun kartı ve okunamayan sürüm: istek reddedilir.
        using var yabanci = await GonderAsync(istemci, ayrinti, kaydet, ("SurumDamgasi", Surum), ("Kartlar[0].KartId", "99"));
        using var surumsuz = await GonderAsync(istemci, ayrinti, kaydet, ("SurumDamgasi", "bozuk"), ("Kartlar[0].KartId", "1"));
        Assert.Equal(HttpStatusCode.BadRequest, yabanci.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, surumsuz.StatusCode);
    }

    [Fact]
    public async Task TamamlananBasvuruYenidenAcilabilir_YayinlananAcilamaz()
    {
        var kart = YazOkuluTestVerisi.Kart();
        kart.Gorus = YazOkuluGorusu.Uygun;
        var b = Gonderilmis(kart);
        b.Durum = YazOkuluBasvuruDurumu.GorusTamamlandi;
        using var istemci = await GirisAsync(Uygulama(new SahteYazOkuluVerisi { Basvuru = b }), "42012", Roller.KomisyonUyesi);

        var tamam = await SayfaAsync(istemci, "/Bolum/YazOkulu/Ayrinti/7");
        Assert.Contains("/Bolum/YazOkulu/YenidenAc/7", tamam);
        Assert.DoesNotContain("GorusKaydet", tamam);

        b.Donem.SonucYayinlanmaZamani = DateTime.UtcNow;
        var yayinli = await SayfaAsync(istemci, "/Bolum/YazOkulu/Ayrinti/7");
        Assert.DoesNotContain("YenidenAc", yayinli);
        Assert.Contains(YazOkuluGorusKurallari.Yayinlandi, yayinli);

        using var yanit = await GonderAsync(istemci, "/Bolum/YazOkulu", "/Bolum/YazOkulu/YenidenAc/7", ("surumDamgasi", Surum));
        Assert.Equal("/Bolum/YazOkulu/Ayrinti/7", Konum(yanit));
        Assert.Contains("role=\"alert\" class=\"pnl-islem-hata\">" + YazOkuluGorusKurallari.Yayinlandi, await SayfaAsync(istemci, "/Bolum/YazOkulu/Ayrinti/7"));
    }

    [Theory]
    [InlineData("2023", "Yks", "tablo.xlsx", "a", "Yalnızca CSV dosyası yüklenebilir.")]
    [InlineData("2023", "Yks", "tablo.csv", "", "Dosya boş.")]
    [InlineData("2023", "", "tablo.csv", "a", "Sınavı seçin (YKS veya DGS).")]
    [InlineData("", "Yks", "tablo.csv", "a", "Tablonun yılını yazın.")]
    [InlineData("2023", "Yks", "tablo.csv", "Program kodu\n1", "Üniversite")]
    public async Task GecersizTabanPuanDosyasiYuklenmez(string yil, string sinav, string ad, string icerik, string beklenen)
    {
        using var istemci = await GirisAsync(Uygulama(new SahteYazOkuluVerisi()), "42013", Roller.KomisyonUyesi);
        var sayfa = await istemci.GetStringAsync("/Bolum/YazOkuluVerileri/TabanPuanlari", Iptal);
        using var form = new MultipartFormDataContent
        {
            { new StringContent(yil), "Form.Yil" }, { new StringContent(sinav), "Form.Sinav" }, { new StringContent(Belirtec(sayfa)), "__RequestVerificationToken" },
            { new ByteArrayContent(Encoding.UTF8.GetBytes(icerik)), "dosya", ad },
        };

        using var yanit = await istemci.PostAsync("/Bolum/YazOkuluVerileri/TabanPuaniYukle", form, Iptal);

        var html = await FormSayfasiAsync(yanit);
        var hatalar = html[html.IndexOf("Dosya yüklenmedi", StringComparison.Ordinal)..];
        Assert.Contains(beklenen, hatalar[..hatalar.IndexOf("</div>", StringComparison.Ordinal)]);
    }

    [Fact]
    public async Task VeriSayfalariAcilir()
    {
        var veri = new SahteYazOkuluVerisi
        {
            Tablolar = [new OsymTabloOzeti(1, 2023, OsymSinavi.Yks, "sentetik.csv", DateTime.UtcNow, "Sentetik Üye", 12, true)],
            DersDurumlari = [new DersYazDurumuSatiri(101, "SNT001", "Sentetik Ders 1", 3, YazOkuluDurumu.Aciliyor), new DersYazDurumuSatiri(102, "SNT002", "Sentetik Ders 2", null, null)],
        };
        using var istemci = await GirisAsync(Uygulama(veri), "42014", Roller.KomisyonUyesi);

        var puanlar = await SayfaAsync(istemci, "/Bolum/YazOkuluVerileri/TabanPuanlari");
        Assert.Contains("sentetik.csv", puanlar);
        Assert.Contains("ÖSYM program kodu tanımlı değil (YKS, DGS)", puanlar);
        Assert.All(OsymTabanPuanCsv.Sutunlar, s => Assert.Contains($"<li>{s}</li>", puanlar));

        var dersler = await SayfaAsync(istemci, "/Bolum/YazOkuluVerileri/DersDurumlari");
        Assert.Contains("name=\"Satirlar[1].DersId\" value=\"102\"", dersler);
        Assert.Contains("name=\"Satirlar[0].Onceki\" value=\"Aciliyor\"", dersler);
        Assert.Contains("<option value=\"Aciliyor\" selected=\"selected\">", dersler);
        SatirIciBetikYok(puanlar + dersler);

        // Geçmiş yıl ve sonucu yayınlanmış yıl salt okunur; aralık dışı yıl bulunamaz.
        Assert.DoesNotContain("Durumları kaydet", await SayfaAsync(istemci, $"/Bolum/YazOkuluVerileri/DersDurumlari?yil={BuYil - 1}"));
        veri.Donemler = [Donem(1, BuYil, acik: false, yayinlandi: true)];
        Assert.DoesNotContain("Durumları kaydet", await SayfaAsync(istemci, $"/Bolum/YazOkuluVerileri/DersDurumlari?yil={BuYil}"));
        using var aralikDisi = await istemci.GetAsync($"/Bolum/YazOkuluVerileri/DersDurumlari?yil={BuYil + 5}", Iptal);
        Assert.Equal(HttpStatusCode.NotFound, aralikDisi.StatusCode);
    }

    [Fact]
    public async Task DersDurumlariDegismediyseVeyaMufredatDegistiyseYazilmaz()
    {
        var veri = new SahteYazOkuluVerisi { DersDurumlari = [new DersYazDurumuSatiri(101, "SNT001", "Sentetik Ders 1", 3, YazOkuluDurumu.Aciliyor)] };
        using var istemci = await GirisAsync(Uygulama(veri), "42015", Roller.KomisyonUyesi);
        const string sayfa = "/Bolum/YazOkuluVerileri/DersDurumlari", kaydet = "/Bolum/YazOkuluVerileri/DersDurumlariKaydet";
        (string, string)[] satir = [("Yil", $"{BuYil}"), ("Satirlar[0].DersId", "101"), ("Satirlar[0].Durum", "Aciliyor")];

        using var ayni = await GonderAsync(istemci, sayfa, kaydet, [("MufredatId", "1"), ("Satirlar[0].Onceki", "Aciliyor"), .. satir]);
        Assert.Equal($"{sayfa}?yil={BuYil}", Konum(ayni));
        Assert.Contains("Değişiklik yok.", await SayfaAsync(istemci, sayfa));

        using var eski = await GonderAsync(istemci, sayfa, kaydet, [("MufredatId", "9"), .. satir]);
        Assert.Equal(HttpStatusCode.Redirect, eski.StatusCode);
        Assert.Contains("Geçerli müfredat bu sırada değişti.", await SayfaAsync(istemci, sayfa));

        using var yinelenen = await GonderAsync(istemci, sayfa, kaydet, [("MufredatId", "1"), ("Satirlar[1].DersId", "101"), .. satir]);
        Assert.Equal(HttpStatusCode.BadRequest, yinelenen.StatusCode);
    }

    // ---- Sentetik kayıtlar ----

    private static readonly string Surum = Convert.ToBase64String([1, 2, 3, 4, 5, 6, 7, 8]);

    private static YazOkuluBasvurusu Gonderilmis(params YazOkuluDersKarti[] kartlar)
    {
        var b = YazOkuluTestVerisi.Gonderilmis(kartlar.Length == 0 ? [YazOkuluTestVerisi.Kart()] : kartlar);
        b.SurumDamgasi = [1, 2, 3, 4, 5, 6, 7, 8];
        b.GonderilmeZamani = new DateTime(2027, 6, 1, 9, 0, 0, DateTimeKind.Utc);
        return b;
    }

    private static YazOkuluDonemOzeti Donem(int id, short yil, bool acik, int bekleyen = 0, int tamamlanan = 0, bool yayinlandi = false, int epostasiGitmeyen = 0) =>
        new(id, yil, acik, DateTime.UtcNow, acik ? null : DateTime.UtcNow, yayinlandi ? DateTime.UtcNow : null, 0, bekleyen, tamamlanan, epostasiGitmeyen);
}

/// <summary>Bellekteki tek sentetik başvuru ve listeler; hiçbir sorgu veritabanına gitmez.</summary>
internal sealed class SahteYazOkuluVerisi : IYazOkuluVerisi
{
    private int _cagri;

    public int CagriSayisi => _cagri;
    public YazOkuluBasvurusu? Basvuru { get; set; }
    public YazOkuluDonemi? AcikDonem { get; set; } = new() { Id = 1, Yil = 2027, Acik = true };
    public bool ProfilVar { get; set; } = true;
    public IReadOnlyList<string> Eksikler { get; set; } = [];
    public IReadOnlyList<OsymProgramSecenegi> Programlar { get; set; } = [];
    public IReadOnlyList<YazOkuluDonemOzeti> Donemler { get; set; } = [];
    public IReadOnlyList<YazOkuluListeSatiri> Liste { get; set; } = [];
    public IReadOnlyList<OsymTabloOzeti> Tablolar { get; set; } = [];
    public IReadOnlyList<DersYazDurumuSatiri> DersDurumlari { get; set; } = [];

    private Task<T> Ver<T>(T deger)
    {
        Interlocked.Increment(ref _cagri);
        return Task.FromResult(deger);
    }

    public Task<YazOkuluDonemi?> AcikDonemAsync(CancellationToken iptal = default) => Ver(AcikDonem);
    public Task<IReadOnlyList<YazOkuluBasvurusu>> OgrencininBasvurulariAsync(string kullaniciId, CancellationToken iptal = default) =>
        Ver<IReadOnlyList<YazOkuluBasvurusu>>(Basvuru?.OgrenciKullaniciId == kullaniciId ? [Basvuru] : []);
    public Task<YazOkuluBasvurusu?> BasvuruAsync(int id, CancellationToken iptal = default) => Ver(Basvuru?.Id == id ? Basvuru : null);
    public Task<BasvuruKontrolleri?> OnKontrollerAsync(int basvuruId, CancellationToken iptal = default) => Ver<BasvuruKontrolleri?>(
        Basvuru is null ? null : YazOkuluOnKontrolleri.Hesapla(Basvuru, new Dictionary<int, YazOkuluDurumu>(), YazOkuluTestVerisi.Ayar));
    public Task<IReadOnlyList<string>> EksiklerAsync(YazOkuluBasvurusu b, CancellationToken iptal = default) => Ver(Eksikler);
    public Task<bool> ProfilVarMiAsync(string kullaniciId, CancellationToken iptal = default) => Ver(ProfilVar);
    public Task<IReadOnlyList<YazDersSecenegi>> DerslerAsync(int mufredatId, CancellationToken iptal = default) =>
        Ver<IReadOnlyList<YazDersSecenegi>>([new YazDersSecenegi(101, "SNT001", "Sentetik Ders 1", 3), new YazDersSecenegi(102, "SNT002", "Sentetik Ders 2", null)]);
    public Task<IReadOnlyDictionary<int, string>> OgretimDilleriAsync(CancellationToken iptal = default) =>
        Ver<IReadOnlyDictionary<int, string>>(new Dictionary<int, string> { [1] = "Türkçe", [2] = "İngilizce" });
    public Task<IReadOnlyList<OsymProgramSecenegi>> ProgramAraAsync(YazOkuluBasvurusu b, string? arama, CancellationToken iptal = default) => Ver(Programlar);
    public Task<OsymProgramSecenegi?> ProgramAsync(int programId, CancellationToken iptal = default) => Ver(Programlar.SingleOrDefault(p => p.Id == programId));
    public Task<YazOkuluBelgesi?> BelgeAsync(int basvuruId, int belgeId, CancellationToken iptal = default)
    {
        var belge = Basvuru?.Id == basvuruId ? Basvuru.Belgeler.SingleOrDefault(d => d.Id == belgeId) : null;
        if (belge is not null) belge.Basvuru = Basvuru!;
        return Ver(belge);
    }
    public Task<IReadOnlyList<YazOkuluDonemOzeti>> DonemlerAsync(CancellationToken iptal = default) => Ver(Donemler);
    public Task<IReadOnlyList<YazOkuluListeSatiri>> ListeAsync(int donemId, CancellationToken iptal = default) => Ver(Liste);
    public Task<YazOkuluBasvurusu?> GonderilmisAsync(int id, CancellationToken iptal = default) =>
        Ver(Basvuru?.Id == id && Basvuru.Durum != YazOkuluBasvuruDurumu.Taslak ? Basvuru : null);
    public Task<IReadOnlyList<OsymTabloOzeti>> OsymTablolariAsync(CancellationToken iptal = default) => Ver(Tablolar);
    public Task<GecerliMufredat?> GecerliMufredatAsync(CancellationToken iptal = default) => Ver<GecerliMufredat?>(new GecerliMufredat(1, "Sentetik Müfredat"));
    public Task<IReadOnlyList<DersYazDurumuSatiri>> DersDurumlariAsync(int mufredatId, short yil, CancellationToken iptal = default) => Ver(DersDurumlari);
}
