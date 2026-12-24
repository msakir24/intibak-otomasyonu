using System.Net;
using System.Reflection;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Areas.Bolum.Controllers;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Intibak.Tests.Panel;

// Bölüm paneli uçtan uca: gerçek giriş, çerez, politikalar ve kayıt bazlı yetki; veri bellekte ve sentetiktir.
// Bellek verisi taslağı elemediği için taslağın gizliliği sayfa modeli ve yetki katmanında sınanır.
public class PanelErisimTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    private async Task<HttpClient> PersonelAsync(string no, string rol)
    {
        if (!uygulama.Depo.Var(no)) await uygulama.HesapOlusturAsync(no, rol);
        var istemci = uygulama.CerezliIstemci();
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private static string Konum(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        var konum = yanit.Headers.Location!;
        return konum.IsAbsoluteUri ? konum.PathAndQuery : konum.OriginalString;
    }

    // ---- Görüntüleme: üç rol aynı salt okunur ekranları görür ----

    [Theory]
    [InlineData("40001", Roller.KomisyonUyesi)]
    [InlineData("40002", Roller.KomisyonBaskani)]
    [InlineData("40003", Roller.BolumBaskani)]
    public async Task PersonelGonderilmisBasvuruyuGorur_TelefonGosterilmez(string no, string rol)
    {
        var istemci = await PersonelAsync(no, rol);

        var yanit = await istemci.GetAsync("/Bolum/Basvurular/Ayrinti/1", Iptal);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var html = await MetinAsync(yanit);
        Assert.Contains("M-2026-90001", html);
        Assert.Contains("Sentetik Öğrenci", html);
        Assert.Contains("SNT101", html);
        Assert.Contains("Talep edildi", html);
        Assert.Contains("sentetik-transkript.pdf", html);
        Assert.DoesNotContain(BellekPanelVerisi.SentetikTelefon, html);
    }

    [Fact]
    public async Task ListeGonderilmisBasvuruyuGosterir_TaslagiGostermez()
    {
        var istemci = await PersonelAsync("40010", Roller.KomisyonUyesi);

        var html = await MetinAsync(await istemci.GetAsync("/Bolum/Basvurular?donem=1", Iptal));

        Assert.Contains("M-2026-90001", html);
        Assert.Contains("1</span> gönderilmiş başvuru", html);
        Assert.DoesNotContain("M-2026-90002", html);
        Assert.DoesNotContain("Taslak Sahibi", html);
    }

    [Fact]
    public async Task CsvAyniSuzgeciKullanirVeTaslagiIcermez()
    {
        using var istemci = await PersonelAsync("40014", Roller.BolumBaskani);
        using var yanit = await istemci.GetAsync("/Bolum/Basvurular/Csv?donem=1&ara=Sentetik&durum=Yeni", Iptal);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Equal("text/csv", yanit.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", yanit.Content.Headers.ContentDisposition?.DispositionType);
        Assert.True(yanit.Headers.CacheControl?.NoStore);
        var baytlar = await yanit.Content.ReadAsByteArrayAsync(Iptal);
        Assert.True(baytlar.AsSpan().StartsWith(System.Text.Encoding.UTF8.GetPreamble()));
        var metin = System.Text.Encoding.UTF8.GetString(baytlar);
        Assert.Contains("Sentetik Öğrenci", metin);
        Assert.DoesNotContain("Taslak Sahibi", metin);

        using var bos = await istemci.GetAsync("/Bolum/Basvurular/Csv?donem=1&ara=Sentetik&durum=Inceleniyor", Iptal);
        Assert.Equal(HttpStatusCode.OK, bos.StatusCode);
        Assert.DoesNotContain("Sentetik Öğrenci", await bos.Content.ReadAsStringAsync(Iptal));
    }

    [Theory]
    [InlineData("/Bolum/Basvurular?donem=1&durum=Taslak")]
    [InlineData("/Bolum/Basvurular?donem=1&ara=Taslak")]
    [InlineData("/Bolum/Basvurular?donem=1&ara=M-2026-90002")]
    public async Task SuzgecleTaslakGorunmez(string adres)
    {
        var istemci = await PersonelAsync("40011", Roller.BolumBaskani);
        var html = await MetinAsync(await istemci.GetAsync(adres, Iptal));

        // Aranan metin arama kutusunda geri yazılır; taslak satırı (bağlantısı) ve öğrencisi listede olmamalı.
        Assert.DoesNotContain(">M-2026-90002</a>", html);
        Assert.DoesNotContain("Taslak Sahibi", html);
    }

    [Fact]
    public async Task DonemSayfasiTaslagiSaymaz()
    {
        var istemci = await PersonelAsync("40012", Roller.KomisyonUyesi);
        var html = await MetinAsync(await istemci.GetAsync("/Bolum", Iptal));

        Assert.Contains("Ders muafiyeti başvuruları", html);
        Assert.DoesNotContain("Taslak Sahibi", html);
        Assert.DoesNotContain("2 başvuru", html);
    }

    [Fact]
    public async Task GirisSayfasiTeknolojiFakultesiHologramiylaBiter_DigerSayfalardaHologramYok()
    {
        var istemci = await PersonelAsync("40013", Roller.BolumBaskani);

        var giris = await MetinAsync(await istemci.GetAsync("/Bolum", Iptal));
        Assert.Contains("data-holo", giris);
        Assert.Contains("Holografik model: Teknoloji Fakültesi binasının çizgisel yorumu", giris);
        Assert.Contains("https://selcuk.edu.tr/birim/teknoloji/5348", giris);
        Assert.DoesNotContain("rektörlük", giris);

        Assert.DoesNotContain("data-holo", await MetinAsync(await istemci.GetAsync("/Bolum/Basvurular?donem=1", Iptal)));
        Assert.DoesNotContain("data-holo", await MetinAsync(await istemci.GetAsync("/Bolum/Basvurular/Ayrinti/1", Iptal)));
    }

    [Theory]
    [InlineData("40030", Roller.KomisyonUyesi, "Komisyon üyesi")]
    [InlineData("40031", Roller.BolumBaskani, "Bölüm başkanı")]
    public async Task ProfilimKendiBilgileriniVeParolaBaglantisiniGosterir(string no, string rol, string gorev)
    {
        var istemci = await PersonelAsync(no, rol);

        var html = await MetinAsync(await istemci.GetAsync("/Bolum/Profilim", Iptal));

        Assert.Contains("Personel numarası", html);
        Assert.Contains(no, html);
        Assert.Contains(gorev, html);
        Assert.Contains("href=\"/Parola/Degistir\"", html);
        Assert.Contains("aria-current=\"page\" href=\"/Bolum/Profilim\"", html);
    }

    // ---- Taslak ve başka kayıtlar: varlığı açığa çıkmadan "bulunamadı" ----

    [Theory]
    [InlineData("/Bolum/Basvurular/Ayrinti/2")]            // taslak başvuru
    [InlineData("/Bolum/Basvurular/Belge/2?belgeId=12")]  // taslağın belgesi
    [InlineData("/Bolum/Basvurular/Belge/1?belgeId=12")]  // başka başvurunun belgesi
    [InlineData("/Bolum/Basvurular/Ayrinti/99")]           // olmayan başvuru
    [InlineData("/Bolum/Basvurular?donem=99")]             // olmayan dönem
    [InlineData("/Bolum/Basvurular/Csv?donem=99")]
    [InlineData("/Bolum/Basvurular/Excel?donem=99")]
    public async Task TaslakVeOlmayanKayitBulunamaz(string adres)
    {
        var istemci = await PersonelAsync("40020", Roller.KomisyonBaskani);
        var yanit = await istemci.GetAsync(adres, Iptal);

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        Assert.DoesNotContain("Taslak Sahibi", await MetinAsync(yanit));
    }

    // ---- Öğrenci ve oturumsuz kullanıcı ----

    [Theory]
    [InlineData("/Bolum/Basvurular?donem=1")]
    [InlineData("/Bolum/Basvurular/Csv?donem=1")]
    [InlineData("/Bolum/Basvurular/Excel?donem=1")]
    [InlineData("/Bolum/Basvurular/Ayrinti/1")]
    [InlineData("/Bolum/Basvurular/Belge/1?belgeId=11")]
    [InlineData("/Bolum/Yazilar?donem=1")]
    [InlineData("/Bolum/Yazilar/Pdf/1")]
    [InlineData("/Bolum/Basvurular/KararPdf/1")]
    [InlineData("/Bolum/Basvurular/KararExcel/1")]
    [InlineData("/Bolum/Profilim")]
    public async Task OgrenciPanelSayfalarinaErisemez(string adres)
    {
        if (!uygulama.Depo.Var("100000230")) await uygulama.HesapOlusturAsync("100000230", Roller.Ogrenci);
        var istemci = uygulama.CerezliIstemci();
        await BellekKimlikUygulamasi.GirisYapAsync(istemci, "100000230");

        Assert.StartsWith("/Hesap/ErisimEngellendi", Konum(await istemci.GetAsync(adres, Iptal)));
    }

    [Theory]
    [InlineData("/Bolum/Basvurular?donem=1")]
    [InlineData("/Bolum/Basvurular/Csv?donem=1")]
    [InlineData("/Bolum/Basvurular/Excel?donem=1")]
    [InlineData("/Bolum/Basvurular/Ayrinti/1")]
    [InlineData("/Bolum/Basvurular/Belge/1?belgeId=11")]
    [InlineData("/Bolum/Yazilar?donem=1")]
    [InlineData("/Bolum/Yazilar/Pdf/1")]
    public async Task OturumsuzKullaniciGiriseYonlendirilir(string adres)
    {
        Assert.StartsWith("/Hesap/Giris", Konum(await uygulama.CerezliIstemci().GetAsync(adres, Iptal)));
    }

    // ---- Uç nokta envanteri: okuma ve yazma eylemleri ayrı politikalar ister ----

    [Fact]
    public void BolumEylemleriOkumaVeYazmaPolitikalariniIster()
    {
        var eylemler = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && t.GetCustomAttribute<AreaAttribute>()?.RouteValue == "Bolum")
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .ToList();

        string[] yazDonemEylemleri =
        [
            nameof(YazOkuluController.DonemAc), nameof(YazOkuluController.DonemKapat), nameof(YazOkuluController.Yayinla), nameof(YazOkuluController.EpostaGonder),
        ];

        Assert.NotEmpty(eylemler);
        Assert.All(eylemler, m =>
        {
            var yontemler = m.GetCustomAttributes<HttpMethodAttribute>().SelectMany(a => a.HttpMethods).ToList();
            if (yontemler.Contains("POST"))
            {
                Assert.Equal(["POST"], yontemler);
                // Müfredat etkinleştirme yalnızca bölüm başkanıdır (MufredatYonetimi); belge ayarları kendi politikasındadır.
                // Yaz okulu dönemini ve sonuç yayınını yalnızca komisyon başkanı yönetir (Karar Y-8).
                var politika = m.DeclaringType == typeof(BelgeAyarlariController)
                    ? Politikalar.BelgeAyarlari
                    : m.DeclaringType == typeof(MufredatController) || m.DeclaringType == typeof(MufredatAktarimiController)
                        ? Politikalar.MufredatYonetimi
                        : m.DeclaringType == typeof(YazOkuluController) && yazDonemEylemleri.Contains(m.Name)
                            ? Politikalar.KuralAyarlari
                            : Politikalar.Komisyon;
                Assert.Equal(politika, m.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
            }
            else
            {
                Assert.Equal(["GET"], yontemler);
                // Müfredat ekranı başvuru değil müfredat görüntüler: panele giren her rol (BolumPaneli). İçe aktarma
                // ekranı ve şablonu yalnızca bölüm başkanınındır.
                var politika = m.DeclaringType == typeof(KuralAyarlariController)
                    ? Politikalar.KuralAyarlari
                    : m.DeclaringType == typeof(OgrenciAdinaBasvuruController)
                    ? Politikalar.Komisyon
                    : m.DeclaringType == typeof(MufredatAktarimiController)
                    ? Politikalar.MufredatYonetimi
                    : m.DeclaringType == typeof(MufredatController) || m.DeclaringType == typeof(ProfilimController)
                        ? Politikalar.BolumPaneli
                        : Politikalar.BasvuruGoruntuleme;
                Assert.Equal(politika, m.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
            }
        });
    }
}
