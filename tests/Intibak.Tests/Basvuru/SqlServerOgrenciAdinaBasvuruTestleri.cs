using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Basvuru;

[Collection("Intibak SQL Server")]
public sealed class SqlServerOgrenciAdinaBasvuruTestleri
{
    private const string Yol = "/Bolum/OgrenciAdinaBasvuru";

    [SqlServerFact]
    public async Task KomisyonIkiOgrenciyiTekYaziylaBelgeleriVeDenetimKaydiylaOlusturur()
    {
        using var uygulama = new SqlBasvuruTestUygulamasi();
        var iptal = TestContext.Current.CancellationToken;
        await uygulama.HazirlaAsync(iptal);
        var (aktor, nolar) = await KimlikleriHazirlaAsync(uygulama.Services, iptal);
        using var istemci = Istemci(uygulama);
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, aktor.UserName!)).StatusCode);
        var belirtec = await BelirtecAsync(istemci, iptal);
        var sayi = $"SQL-ADINA-{Guid.NewGuid():N}";

        using (var belirtecsiz = Form(sayi, nolar))
            Assert.Equal(HttpStatusCode.BadRequest, (await istemci.PostAsync(Yol, belirtecsiz, iptal)).StatusCode);
        using (var form = Form(sayi, nolar, belirtec))
            Assert.Equal(HttpStatusCode.Redirect, (await istemci.PostAsync(Yol, form, iptal)).StatusCode);

        await using var kapsam = uygulama.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var kayitlar = await db.MuafiyetBasvurulari.AsNoTracking().AsSplitQuery()
            .Include(b => b.GelenYazi).Include(b => b.Belgeler).Include(b => b.TranskriptDersleri)
            .Where(b => b.GelenYazi!.Sayi == sayi).ToListAsync(iptal);
        Assert.Equal(2, kayitlar.Count);
        Assert.Single(kayitlar.Select(b => b.GelenYaziId).Distinct());
        Assert.All(kayitlar, b =>
        {
            Assert.Equal(BasvuruDurumu.Yeni, b.Durum);
            Assert.NotNull(b.MufredatId);
            Assert.Equal(GirisTuru.DikeyGecis, b.KayitSekli);
            Assert.Equal(3, b.Belgeler.Count);
            Assert.Single(b.Belgeler, b => b.Tur == BelgeTuru.Dilekce);
            Assert.All(b.Belgeler, belge => Assert.Equal(BelgeKontrolDurumu.ElleDogrulandi, belge.KontrolDurumu));
            var ders = Assert.Single(b.TranskriptDersleri);
            Assert.Equal(b.Belgeler.Single(belge => belge.Tur == BelgeTuru.DersIcerigi).Id, ders.IcerikBelgeId);
        });
        var idler = kayitlar.Select(b => (int?)b.Id).ToArray();
        var denetim = await db.IslemKayitlari.AsNoTracking().Where(k => idler.Contains(k.BasvuruId)).ToListAsync(iptal);
        Assert.Equal(2, denetim.Count);
        Assert.All(denetim, k =>
        {
            Assert.Equal(aktor.Id, k.KullaniciId);
            Assert.Equal(IslemTuru.BasvuruGonderildi, k.Tur);
            Assert.Contains("elleDogrulananBelgeler", k.Ayrinti, StringComparison.Ordinal);
        });
        Assert.Equal(6, Directory.GetFiles(uygulama.BelgeKlasoru).Length);

        // Öğrenci adına yüklenen imzalı başvuru dilekçesinin özgün baytları öğrenciye sunulur.
        var ogrenciId = $"id-{nolar[0]}";
        var ogrenciKaydi = kayitlar.Single(b => b.OgrenciKullaniciId == ogrenciId);
        using (var dilekceIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/DilekcePdf/{ogrenciKaydi.Id}"))
        {
            dilekceIstegi.Headers.Add(TestKimligi.NoBasligi, nolar[0]);
            using var dilekceYaniti = await istemci.SendAsync(dilekceIstegi, iptal);
            Assert.Equal(HttpStatusCode.OK, dilekceYaniti.StatusCode);
            Assert.True(dilekceYaniti.Headers.CacheControl?.NoStore);
            Assert.Contains("nosniff", dilekceYaniti.Headers.GetValues("X-Content-Type-Options"));
            Assert.Equal("%PDF-Sentetik"u8.ToArray(), await dilekceYaniti.Content.ReadAsByteArrayAsync(iptal));
        }

        using var tekrar = Form(sayi, nolar, belirtec);
        using var reddedildi = await istemci.PostAsync(Yol, tekrar, iptal);
        Assert.Contains("mevcut başvurusu veya taslağı var",
            WebUtility.HtmlDecode(await reddedildi.Content.ReadAsStringAsync(iptal)), StringComparison.Ordinal);
        Assert.Equal(6, Directory.GetFiles(uygulama.BelgeKlasoru).Length);
        Assert.Equal(2, await db.MuafiyetBasvurulari.CountAsync(b => b.GelenYazi!.Sayi == sayi, iptal));
    }

    [SqlServerFact]
    public async Task EksikHataliVeyaOtomatikReddedilenIkinciOgrenciTumGrubuEngeller()
    {
        using var uygulama = new SqlBasvuruTestUygulamasi();
        var iptal = TestContext.Current.CancellationToken;
        await uygulama.HazirlaAsync(iptal);
        var (aktor, nolar) = await KimlikleriHazirlaAsync(uygulama.Services, iptal);
        using var kontrollu = uygulama.WithWebHostBuilder(builder =>
            builder.UseSetting(BelgeKontrolAyarlari.EtkinlikAnahtari, "true")
                .ConfigureTestServices(s => s.AddSingleton<IBelgeKontrolu, TestBelgeKontrolu>()));
        using var istemci = Istemci(kontrollu);
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, aktor.UserName!)).StatusCode);
        var belirtec = await BelirtecAsync(istemci, iptal);
        var sayi = $"SQL-ADINA-HATA-{Guid.NewGuid():N}";
        await using var kapsam = uygulama.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var ilkDenetimSayisi = await db.IslemKayitlari.CountAsync(k => k.KullaniciId == aktor.Id &&
            k.Tur == IslemTuru.BasvuruGonderildi, iptal);

        foreach (var (hata, beklenen) in new[]
        {
            ("dilekce", "Dilekçe PDF'sini yükleyin"),
            ("imza", "Dosya bir PDF belgesi değil"),
            ("otomatik", "Belge kontrolden geçmedi"),
            ("icerik", "Bu öğrenci için yüklenen içerik belgelerinden birini seçin"),
            ("boyut", "Dosya en fazla 10 MB olabilir"),
            ("hesap", "numaralı öğrenci hesabı bulunamadı"),
        })
        {
            using var form = Form(sayi, nolar, belirtec, hata);
            using var reddedildi = await istemci.PostAsync(Yol, form, iptal);
            Assert.Equal(HttpStatusCode.OK, reddedildi.StatusCode);
            Assert.Contains(beklenen, WebUtility.HtmlDecode(await reddedildi.Content.ReadAsStringAsync(iptal)), StringComparison.Ordinal);
            Assert.Empty(Directory.GetFiles(uygulama.BelgeKlasoru));
        }

        using var denetimArizali = uygulama.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(s => s.AddScoped<IDenetimKaydi, IkinciKayittaArizalananDenetim>()));
        using var arizaliIstemci = Istemci(denetimArizali);
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(arizaliIstemci, aktor.UserName!)).StatusCode);
        var arizaliBelirtec = await BelirtecAsync(arizaliIstemci, iptal);
        using var kayit = Form(sayi, nolar, arizaliBelirtec);
        using var ariza = await arizaliIstemci.PostAsync(Yol, kayit, iptal);
        Assert.Equal(HttpStatusCode.InternalServerError, ariza.StatusCode);
        Assert.Empty(Directory.GetFiles(uygulama.BelgeKlasoru));

        Assert.False(await db.GelenYazilar.AnyAsync(y => y.Sayi == sayi, iptal));
        Assert.False(await db.MuafiyetBasvurulari.AnyAsync(b => nolar.Contains(b.Ogrenci.UserName!), iptal));
        Assert.Equal(ilkDenetimSayisi, await db.IslemKayitlari.CountAsync(k => k.KullaniciId == aktor.Id &&
            k.Tur == IslemTuru.BasvuruGonderildi, iptal));
    }

    [Theory]
    [InlineData(Roller.Ogrenci)]
    [InlineData(Roller.BolumBaskani)]
    [InlineData(Roller.SistemYoneticisi)]
    public async Task KomisyonDisindakiRollerFormuAcamaz(string rol)
    {
        using var uygulama = new KimlikliTestUygulamasi();
        using var istemci = Istemci(uygulama);
        istemci.DefaultRequestHeaders.Add(TestKimligi.NoBasligi, "999900091");
        istemci.DefaultRequestHeaders.Add(TestKimligi.RolBasligi, rol);
        var iptal = TestContext.Current.CancellationToken;
        using var get = await istemci.GetAsync(Yol, iptal);
        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);
        using var form = Form("Yetki testi", ["99001", "99002"]);
        using var post = await istemci.PostAsync(Yol, form, iptal);
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
    }

    private static async Task<(Kullanici Aktor, string[] Nolar)> KimlikleriHazirlaAsync(IServiceProvider hizmetler, CancellationToken iptal)
    {
        await using var kapsam = hizmetler.CreateAsyncScope();
        var roller = kapsam.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var rol in new[] { Roller.KomisyonUyesi, Roller.Ogrenci })
            if (!await roller.RoleExistsAsync(rol))
                Assert.True((await roller.CreateAsync(new IdentityRole(rol))).Succeeded);

        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        const string aktorNo = "999900090";
        var aktor = await kullanicilar.FindByNameAsync(aktorNo);
        if (aktor is null)
        {
            aktor = new Kullanici { UserName = aktorNo, AdSoyad = "Sentetik Komisyon Üyesi" };
            Assert.True((await kullanicilar.CreateAsync(aktor, BellekKimlikUygulamasi.TestParolasi)).Succeeded);
            Assert.True((await kullanicilar.AddToRoleAsync(aktor, Roller.KomisyonUyesi)).Succeeded);
        }

        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var nolar = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            var no = $"997{Random.Shared.Next(10000000, 99999999)}";
            var ogrenci = new Kullanici { Id = $"id-{no}", UserName = no, AdSoyad = $"Sentetik Başvuru Öğrencisi {i + 1}" };
            Assert.True((await kullanicilar.CreateAsync(ogrenci)).Succeeded);
            Assert.True((await kullanicilar.AddToRoleAsync(ogrenci, Roller.Ogrenci)).Succeeded);
            db.OgrenciProfilleri.Add(new OgrenciProfili
            {
                KullaniciId = ogrenci.Id, CepTelefonu = "5000000000", GirisTuru = GirisTuru.DikeyGecis,
                GirisYili = (short)new TurkiyeSaatiSaglayici().GetLocalNow().Year, OgretimTuru = OgretimTuru.Normal, GuncellenmeZamani = DateTime.UtcNow,
            });
            nolar.Add(no);
        }
        await db.SaveChangesAsync(iptal);
        return (aktor, [.. nolar]);
    }

    private static HttpClient Istemci(WebApplicationFactory<Program> uygulama) =>
        uygulama.CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    private static async Task<string> BelirtecAsync(HttpClient istemci, CancellationToken iptal)
    {
        var html = await istemci.GetStringAsync(Yol, iptal);
        var belirtec = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(belirtec.Success);
        return WebUtility.HtmlDecode(belirtec.Groups[1].Value);
    }

    private static MultipartFormDataContent Form(string sayi, string[] nolar, string? belirtec = null, string? hata = null)
    {
        var form = new MultipartFormDataContent();
        void Ekle(string ad, string deger) => form.Add(new StringContent(deger), ad);
        void Pdf(string ad, string dosya, byte[] icerik)
        {
            var veri = new ByteArrayContent(icerik);
            veri.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(veri, ad, dosya);
        }

        if (belirtec is not null) Ekle("__RequestVerificationToken", belirtec);
        Ekle("Sayi", sayi);
        Ekle("Tarih", new TurkiyeSaatiSaglayici().GetLocalNow().ToString("yyyy-MM-dd"));
        for (var i = 0; i < nolar.Length; i++)
        {
            var sorun = i == 1 ? hata : null;
            var alan = $"Ogrenciler[{i}]";
            Ekle($"{alan}.OgrenciNo", sorun == "hesap" ? "000000000001" : nolar[i]);
            Ekle($"{alan}.GeldigiUniversite", "Sentetik Üniversite");
            Ekle($"{alan}.GeldigiFakulteProgram", "Sentetik Program");
            Ekle($"{alan}.TalepTuru", "1");
            Ekle($"{alan}.BelgelerDogrulandi", "true");
            if (sorun != "dilekce") Pdf($"{alan}.Dilekce", "dilekce.pdf", "%PDF-Sentetik"u8.ToArray());
            Pdf($"{alan}.Transkript", "transkript.pdf", sorun switch
            {
                "imza" => "PDF değil"u8.ToArray(),
                "otomatik" => "%PDF-Reddet"u8.ToArray(),
                "boyut" => new byte[BelgeKurallari.EnBuyukBoyut + 1],
                _ => "%PDF-Sentetik"u8.ToArray(),
            });
            Pdf($"{alan}.Icerikler", "icerik.pdf", "%PDF-Sentetik"u8.ToArray());
            Ekle($"{alan}.Dersler[0].Kod", "SQL101");
            Ekle($"{alan}.Dersler[0].Ad", "Sentetik Ders");
            Ekle($"{alan}.Dersler[0].Kredi", "3");
            Ekle($"{alan}.Dersler[0].Akts", "5");
            Ekle($"{alan}.Dersler[0].HarfNotu", "1");
            Ekle($"{alan}.Dersler[0].IcerikBelgeId", sorun == "icerik" ? "100" : "1");
        }
        return form;
    }

    private sealed class TestBelgeKontrolu : IBelgeKontrolu
    {
        public async Task<(BelgeKontrolDurumu Durum, string? Not)> KontrolEtAsync(BelgeTuru tur, Stream icerik, CancellationToken iptal, string? sahibi = null)
        {
            using var okuyucu = new StreamReader(icerik, Encoding.UTF8, leaveOpen: true);
            return (await okuyucu.ReadToEndAsync(iptal)) == "%PDF-Reddet"
                ? (BelgeKontrolDurumu.Gecmedi, "Sentetik kontrol reddi")
                : (BelgeKontrolDurumu.KontrolEdilmedi, null);
        }
    }

    private sealed class IkinciKayittaArizalananDenetim(IntibakDbContext db, TimeProvider zaman) : IDenetimKaydi
    {
        private readonly DenetimKaydi _denetim = new(db, zaman);
        private int _basvuruSayisi;

        public Task YazAsync(IslemTuru tur, DenetimAktoru aktor, object ayrinti, int? basvuruId = null)
        {
            if (tur == IslemTuru.BasvuruGonderildi && ++_basvuruSayisi == 2)
                throw new InvalidOperationException("Sentetik denetim yazma hatası.");

            return _denetim.YazAsync(tur, aktor, ayrinti, basvuruId);
        }
    }
}
