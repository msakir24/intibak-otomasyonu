using System.Net;
using Intibak.Tests.Basvuru;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Panel;

[Collection("Intibak SQL Server")]
public sealed class SqlBasvuruSureTakibiTestleri
{
    [SqlServerFact]
    public async Task GelenYaziTarihiSureyiBelirlerVePanelListeAyrintiCsvAyniSuzgeciIzler()
    {
        var iptal = TestContext.Current.CancellationToken;
        using var app = new SqlBasvuruTestUygulamasi();
        using var tarihliApp = app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(new TestSaati());
            // Test kimliğinin veritabanında hesabı yok; CSV indirme kaydı bellekte tutulur.
            services.AddSingleton<Intibak.Web.Services.IDenetimKaydi>(new BellekKimlikUygulamasi.BellekDenetimKaydi());
        }));
        using var istemci = tarihliApp.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await app.HazirlaAsync(iptal);
        await using var kapsam = tarihliApp.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var donem = await db.Donemler.SingleOrDefaultAsync(d => d.AkademikYil == 2026 && d.Tur == DonemTuru.Guz, iptal)
            ?? new Donem { AkademikYil = 2026, Tur = DonemTuru.Guz };
        var ek = Guid.NewGuid().ToString("N")[..8];
        var yazi = new GelenYazi { DonemId = donem.Id, Sayi = $"SURE-{ek}", Tarih = new(2026, 12, 8) };
        if (donem.Id == 0)
        {
            db.Donemler.Add(donem);
            await db.SaveChangesAsync(iptal);
            yazi.DonemId = donem.Id;
        }

        var geciken = Basvuru("G", "Sentetik Süre Geciken", 15, yazi);
        var yaklasan = Basvuru("Y", "Sentetik Süre Yaklaşan", 11, null);
        db.MuafiyetBasvurulari.AddRange(geciken, yaklasan);
        await db.SaveChangesAsync(iptal);

        var panel = await Oku("/Bolum");
        Assert.Contains($"donem={donem.Id}&sure=Yaklasiyor", panel);
        Assert.Contains($"donem={donem.Id}&sure=Gecikti", panel);

        var yol = $"/Bolum/Basvurular?donem={donem.Id}&ara={ek}&durum=Yeni";
        var gecikenListe = await Oku(yol + "&sure=Gecikti");
        Assert.Contains(geciken.BasvuruNo, gecikenListe);
        Assert.Contains("15.12.2026", gecikenListe);
        Assert.Contains("Süresi geçti", gecikenListe);
        Assert.DoesNotContain(yaklasan.BasvuruNo, gecikenListe);

        var yaklasanListe = await Oku(yol + "&sure=Yaklasiyor");
        Assert.Contains(yaklasan.BasvuruNo, yaklasanListe);
        Assert.Contains("2 iş günü kaldı", yaklasanListe);
        Assert.DoesNotContain(geciken.BasvuruNo, yaklasanListe);
        var baskaDurum = await Oku($"/Bolum/Basvurular?donem={donem.Id}&ara={ek}&durum=Inceleniyor&sure=Gecikti");
        Assert.DoesNotContain(geciken.BasvuruNo, baskaDurum);

        var ayrinti = await Oku($"/Bolum/Basvurular/Ayrinti/{geciken.Id}");
        Assert.Contains("Süresi geçti", ayrinti);
        Assert.Contains("datetime=\"2026-12-15\"", ayrinti);
        var csv = await Oku($"/Bolum/Basvurular/Csv?donem={donem.Id}&ara={ek}&sure=Yaklasiyor");
        Assert.Contains(yaklasan.BasvuruNo, csv);
        Assert.DoesNotContain(geciken.BasvuruNo, csv);

        MuafiyetBasvurusu Basvuru(string sonek, string ad, int gun, GelenYazi? gelen) => new()
        {
            BasvuruNo = $"SURE-{ek}-{sonek}",
            OgrenciKullaniciId = $"sure-{ek}-{sonek}",
            Ogrenci = new() { Id = $"sure-{ek}-{sonek}", UserName = $"sure-{ek}-{sonek}", AdSoyad = ad },
            Donem = donem,
            GelenYazi = gelen,
            Durum = BasvuruDurumu.Yeni,
            GonderilmeZamani = new(2026, 12, gun, 9, 0, 0, DateTimeKind.Utc),
            GeldigiUniversite = "Sentetik Üniversite",
            GeldigiFakulteProgram = "Sentetik Program",
            KayitSekli = GirisTuru.Yks,
            OgretimTuru = OgretimTuru.Normal,
            TalepTuru = MuafiyetTalebiTuru.TumUygunDersler,
        };

        async Task<string> Oku(string adres)
        {
            using var istek = new HttpRequestMessage(HttpMethod.Get, adres);
            istek.Headers.Add(TestKimligi.NoBasligi, "999900090");
            istek.Headers.Add(TestKimligi.RolBasligi, Roller.KomisyonUyesi);
            using var yanit = await istemci.SendAsync(istek, iptal);
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            return WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(iptal));
        }
    }

    private sealed class TestSaati : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);
    }
}
