using System.Net;
using System.Text.Json;
using ClosedXML.Excel;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Panel;

// Toplu liste ve karar çıktılarının indirilmesi işlem kaydına yazılır (Yönerge Md. 31). Üst yazı PDF'i veritabanından
// okunduğu için SqlYazismaTestleri'nde sınanır.
public sealed class IndirmeKaydiTestleri : IDisposable
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private readonly BellekKimlikUygulamasi uygulama = new();

    public IndirmeKaydiTestleri() => uygulama.Panel.Basvurular.Add(new MuafiyetBasvurusu
    {
        Id = 3, BasvuruNo = "M-2026-90003", OgrenciKullaniciId = "ogr-karar",
        Ogrenci = new Kullanici { Id = "ogr-karar", UserName = "100000203", AdSoyad = "Karar Öğrencisi" },
        Durum = BasvuruDurumu.KararHazir, DonemId = BellekPanelVerisi.Guz2026.Id, Donem = BellekPanelVerisi.Guz2026,
        MuafAkts = 0, IntibakSinifi = 1, IntibakYariyili = 1, KomisyonNotu = "Gizli olmayan not",
        KararTamamlanmaZamani = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc),
        Mufredat = new Intibak.Web.Domain.Mufredat
        {
            Ad = "Sentetik", Dersler = [new Ders { Id = 1, Kod = "ZOR101", Ad = "Zorunlu", Yariyil = 1, Tur = DersTuru.Zorunlu }],
        },
    });

    public void Dispose() => uygulama.Dispose();

    [Theory]
    [InlineData("/Bolum/Basvurular/Csv?donem=1&ara=Sentetik&durum=Yeni", "BasvuruListesiCsv", 1)]
    [InlineData("/Bolum/Basvurular/Excel?donem=1&ara=Sentetik&durum=Yeni", "BasvuruListesiExcel", 1)]
    [InlineData("/Bolum/Basvurular/Csv?donem=1&durum=Inceleniyor", "BasvuruListesiCsv", 0)]
    [InlineData("/Bolum/Basvurular/KararPdf/3", "KomisyonKarariPdf", 1)]
    [InlineData("/Bolum/Basvurular/KararExcel/3", "KomisyonKarariExcel", 1)]
    public async Task IndirmeKaydiCiktiDonemVeSatirSayisiniIcerir(string adres, string cikti, int satir)
    {
        await uygulama.HesapOlusturAsync("40100", Roller.BolumBaskani);
        using var istemci = uygulama.CerezliIstemci();
        await BellekKimlikUygulamasi.GirisYapAsync(istemci, "40100");

        using var yanit = await istemci.GetAsync(adres, Iptal);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.True(yanit.Headers.CacheControl?.NoStore);
        var kayit = Assert.Single(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.BelgeIndirildi);
        Assert.Equal("40100", kayit.Aktor.Ad);
        var ayrinti = JsonDocument.Parse(kayit.AyrintiJson).RootElement;
        Assert.Equal(cikti, ayrinti.GetProperty("cikti").GetString());
        Assert.Equal(1, ayrinti.GetProperty("donem").GetInt32());
        Assert.Equal(satir, ayrinti.GetProperty("satir").GetInt32());
        Assert.DoesNotContain("Sentetik", kayit.AyrintiJson); // serbest arama metni kişisel veri olabilir
    }

    [Fact]
    public async Task ExcelListesiCsvIleAyniSuzgeciKullanirVeTaslagiIcermez()
    {
        await uygulama.HesapOlusturAsync("40100", Roller.KomisyonUyesi);
        using var istemci = uygulama.CerezliIstemci();
        await BellekKimlikUygulamasi.GirisYapAsync(istemci, "40100");
        Assert.Contains("/Bolum/Basvurular/Excel?donem=1", await istemci.GetStringAsync("/Bolum/Basvurular?donem=1", Iptal));

        using var yanit = await istemci.GetAsync("/Bolum/Basvurular/Excel?donem=1&ara=0002", Iptal);

        Assert.Equal("basvurular-donem-1.xlsx", yanit.Content.Headers.ContentDisposition?.FileNameStar);
        using var kitap = new XLWorkbook(await yanit.Content.ReadAsStreamAsync(Iptal));
        // Arama hem 100000201 (gönderilmiş) hem 100000202 (taslak) numarasına uyar; taslak listede yoktur.
        Assert.Equal(["M-2026-90001", "M-2026-90003"], kitap.Worksheet(1).RowsUsed().Skip(1).Select(r => r.Cell(1).GetString()).Order());
    }

    [Theory]
    [InlineData("/Bolum/Basvurular/Csv?donem=1")]
    [InlineData("/Bolum/Basvurular/Excel?donem=1")]
    [InlineData("/Bolum/Basvurular/KararPdf/3")]
    public async Task KayitYazilamazsaDosyaVerilmez_SadeHataSayfasiDoner(string adres)
    {
        await uygulama.HesapOlusturAsync("40100", Roller.KomisyonUyesi);
        using var bozuk = uygulama.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IDenetimKaydi>(new YazamayanDenetim())));
        using var istemci = bozuk.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        await BellekKimlikUygulamasi.GirisYapAsync(istemci, "40100");

        using var yanit = await istemci.GetAsync(adres, Iptal);

        Assert.Equal(HttpStatusCode.InternalServerError, yanit.StatusCode);
        Assert.Null(yanit.Content.Headers.ContentDisposition);
        var html = WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));
        Assert.Contains("Bir hata oluştu", html);
        Assert.Contains("Ana sayfaya dön", html);
        Assert.DoesNotContain("Sentetik kayıt hatası", html);
    }

    private sealed class YazamayanDenetim : IDenetimKaydi
    {
        public Task YazAsync(IslemTuru tur, DenetimAktoru aktor, object ayrinti, int? basvuruId = null) =>
            tur == IslemTuru.BelgeIndirildi ? throw new InvalidOperationException("Sentetik kayıt hatası") : Task.CompletedTask;
    }
}
