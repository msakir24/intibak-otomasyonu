using System.Net;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Tests.Basvuru;

public class OgrenciIletiVerisiTestleri
{
    [Fact]
    public void BasvuruYoksaIletiYoktur() => Assert.Null(OgrenciIletiVerisi.Sorgu(Array.Empty<MuafiyetBasvurusu>().AsQueryable(), "ogrenci-1").SingleOrDefault());

    [Fact]
    public void TaslakIcinIletiOlusturulmaz() =>
        Assert.Null(OgrenciIletiVerisi.Sorgu(new[] { YeniBasvuru(BasvuruDurumu.Taslak) }.AsQueryable(), "ogrenci-1").SingleOrDefault());

    [Theory]
    [InlineData("ogrenci-2")]
    [InlineData(null)]
    [InlineData("")]
    public void FarkliVeyaEksikOturumKimligiIletiGoremez(string? kullaniciId) =>
        Assert.Null(OgrenciIletiVerisi.Sorgu(new[] { YeniBasvuru(BasvuruDurumu.Yeni) }.AsQueryable(), kullaniciId).SingleOrDefault());

    [Theory]
    [InlineData(BasvuruDurumu.Yeni)]
    [InlineData(BasvuruDurumu.Inceleniyor)]
    [InlineData(BasvuruDurumu.KararHazir)]
    [InlineData(BasvuruDurumu.UstYaziHazir)]
    [InlineData(BasvuruDurumu.DekanligaGonderildi)]
    public void GonderilmisBasvurudaYalnizcaAlindiBilgisiGosterilir(BasvuruDurumu durum)
    {
        var basvuru = YeniBasvuru(durum);
        basvuru.MuafAkts = 75;
        basvuru.IntibakSinifi = 3;
        basvuru.KomisyonNotu = "Ara karar";

        var ileti = OgrenciIletiVerisi.Sorgu(new[] { basvuru }.AsQueryable(), "ogrenci-1").SingleOrDefault();

        Assert.Equal(new BasvuruAlindiIletisi(basvuru.BasvuruNo, basvuru.GonderilmeZamani), ileti);
        Assert.Equal("20.12.2026", TurkiyeZamani.Tarih(ileti!.GonderilmeZamani!.Value));
    }

    [Fact]
    public void GonderimTarihiYoksaUydurulmaz()
    {
        var basvuru = YeniBasvuru(BasvuruDurumu.Yeni);
        basvuru.GonderilmeZamani = null;

        var ileti = OgrenciIletiVerisi.Sorgu(new[] { basvuru }.AsQueryable(), "ogrenci-1").SingleOrDefault();

        Assert.NotNull(ileti);
        Assert.Null(ileti.GonderilmeZamani);
    }

    [Fact]
    public void SorguYalnizGerekliSutunlariVeOgrencininGonderilenBasvurusunuAlir()
    {
        using var db = new IntibakDbContext(new DbContextOptionsBuilder<IntibakDbContext>()
            .UseSqlServer("Server=veritabani-yok.invalid;Database=Yok").Options);

        // SQL metni üretilir; veritabanı bağlantısı açılmaz.
        var sql = OgrenciIletiVerisi.Sorgu(db.MuafiyetBasvurulari, "ogrenci-1").ToQueryString();
        var secim = sql[sql.IndexOf("SELECT ", StringComparison.Ordinal)..sql.IndexOf("FROM ", StringComparison.Ordinal)];
        Assert.Contains("[BasvuruNo]", secim);
        Assert.Contains("[GonderilmeZamani]", secim);
        Assert.DoesNotContain("[OgrenciKullaniciId]", secim);
        Assert.DoesNotContain("[Durum]", secim);
        Assert.DoesNotContain("[KomisyonNotu]", sql);
        Assert.DoesNotContain("JOIN", sql);
        Assert.Contains("[OgrenciKullaniciId] = @kullaniciId", sql);
        Assert.Contains("[Durum] <> CAST(1 AS tinyint)", sql);
    }

    private static MuafiyetBasvurusu YeniBasvuru(BasvuruDurumu durum) => new()
    {
        BasvuruNo = "M-2026-00001",
        OgrenciKullaniciId = "ogrenci-1",
        Durum = durum,
        OlusturulmaZamani = new DateTime(2026, 12, 19, 20, 0, 0, DateTimeKind.Utc),
        GonderilmeZamani = new DateTime(2026, 12, 19, 22, 0, 0, DateTimeKind.Utc),
    };
}

public class OgrenciIletiPaneliTestleri(KimlikliTestUygulamasi uygulama) : IClassFixture<KimlikliTestUygulamasi>
{
    [Theory]
    [InlineData("999900001", true)]
    [InlineData("999900002", false)]
    public async Task GercekPanelYalnizOturumSahibininIletisiniGosterir(string no, bool iletiVar)
    {
        // Sentetik başvuru, SQL Server'a bağlantı kurmadan gerçek Razor görünümünden geçirilir.
        var basvuru = new MuafiyetBasvurusu
        {
            OgrenciKullaniciId = "id-999900001",
            BasvuruNo = "M-2026-00001",
            Durum = BasvuruDurumu.KararHazir,
            GonderilmeZamani = new DateTime(2026, 12, 19, 22, 0, 0, DateTimeKind.Utc),
            KomisyonNotu = "Öğrenciye yasaklı iç not",
        };
        using var testUygulamasi = uygulama.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<OgrenciIletiKaynagi>(_ => (kimlik, _) =>
            {
                Assert.Equal($"id-{no}", kimlik);
                var ileti = OgrenciIletiVerisi.Sorgu(new[] { basvuru }.AsQueryable(), kimlik).SingleOrDefault();
                return Task.FromResult(ileti);
            })));
        using var istemci = testUygulamasi.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var istek = new HttpRequestMessage(HttpMethod.Get, "/Ogrenci/Basvurularim/YazOkulu");
        istek.Headers.Add(TestKimligi.NoBasligi, no);

        using var yanit = await istemci.SendAsync(istek, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var html = WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        if (iletiVar)
        {
            Assert.Contains("Başvurunuz alındı.", html);
            Assert.Contains("M-2026-00001", html);
            Assert.Contains("20.12.2026", html);
        }
        else
        {
            Assert.Contains("İletiniz bulunmuyor.", html);
            Assert.DoesNotContain("M-2026-00001", html);
        }
        Assert.DoesNotContain("Öğrenciye yasaklı iç not", html);
    }
}
