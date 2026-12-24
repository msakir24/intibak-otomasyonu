using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.Ciktilar;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.Hesap;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Intibak.Tests.Basvuru;

/// <summary>
/// SQL akış testleri yalnızca açıkça verilen, sabitlenmiş test veritabanında çalışır.
/// </summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SqlBasvuruTestUygulamasi.BaglantiDegiskeni)))
            Skip = $"SQL entegrasyon testi için {SqlBasvuruTestUygulamasi.BaglantiDegiskeni} tanımlanmalıdır.";
    }
}

public sealed class SqlBasvuruTestUygulamasi : WebApplicationFactory<Program>
{
    public const string BaglantiDegiskeni = "INTIBAK_SQL_TEST_CONNECTION";
    private readonly string _baglantiDizesi;
    public string BelgeKlasoru { get; } = Path.Combine(Path.GetTempPath(), $"intibak-sql-test-{Guid.NewGuid():N}");
    internal SahteHesapPostasi KayitPostasi { get; } = new();

    public SqlBasvuruTestUygulamasi()
    {
        _baglantiDizesi = Environment.GetEnvironmentVariable(BaglantiDegiskeni)
            ?? throw new InvalidOperationException($"{BaglantiDegiskeni} tanımlı değil.");
        BaglantiyiDogrula(_baglantiDizesi);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:IntibakOtomasyonu", _baglantiDizesi);
        builder.UseSetting("Belgeler:Klasor", BelgeKlasoru);
        builder.UseSetting("Hesap:OgrenciEpostaAlanAdi", "ogrenci.example.test");
        builder.UseSetting("Hesap:GenelAdres", "https://localhost");
        builder.ConfigureTestServices(services => services.AddSingleton<IHesapPostasi>(KayitPostasi));
        builder.ConfigureTestServices(services => services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = "SqlTestOturumu";
                options.DefaultChallengeScheme = TestKimligi.Sema;
            })
            .AddScheme<AuthenticationSchemeOptions, TestKimligi>(TestKimligi.Sema, null)
            .AddPolicyScheme("SqlTestOturumu", null, options =>
                options.ForwardDefaultSelector = context => context.Request.Headers.ContainsKey(TestKimligi.NoBasligi)
                    ? TestKimligi.Sema : IdentityConstants.ApplicationScheme));
    }

    public async Task HazirlaAsync(CancellationToken iptal)
    {
        await using var kapsam = Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        // Program'daki yapılandırmadan çözülen bağlantı da migration'dan önce doğrulanır.
        BaglantiyiDogrula(db.Database.GetDbConnection().ConnectionString);
        await db.Database.MigrateAsync(iptal);

        if (!await db.Mufredatlar.AnyAsync(m => m.Gecerli, iptal))
        {
            db.Mufredatlar.Add(new Intibak.Web.Domain.Mufredat
            {
                Ad = "SQL entegrasyon testi müfredatı",
                Gecerli = true,
                ProgramAkts = 240m,
                OlusturulmaZamani = DateTime.UtcNow,
            });
            await db.SaveChangesAsync(iptal);
        }
    }

    private static void BaglantiyiDogrula(string dize)
    {
        var baglanti = new SqlConnectionStringBuilder(dize);
        var testSunucusu = string.Equals(baglanti.DataSource, @".\SQLEXPRESS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(baglanti.DataSource, @"(localdb)\IntibakTests", StringComparison.OrdinalIgnoreCase);
        if (!string.Equals(baglanti.InitialCatalog, "IntibakOtomasyonu_Test", StringComparison.OrdinalIgnoreCase)
            || !testSunucusu
            || !baglanti.IntegratedSecurity
            || !string.IsNullOrEmpty(baglanti.AttachDBFilename))
        {
            throw new InvalidOperationException(
                "SQL entegrasyon testleri yalnızca .\\SQLEXPRESS veya (localdb)\\IntibakTests üzerindeki IntibakOtomasyonu_Test veritabanında, Windows kimlik doğrulamasıyla çalışabilir.");
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(BelgeKlasoru)) Directory.Delete(BelgeKlasoru, recursive: true);
    }
}

[Collection("Intibak SQL Server")]
public sealed class SqlServerBasvuruAkisTestleri
{
    [SqlServerFact]
    public async Task BasvuruTaslagiGonderimSayacVeBelgeErisimiGercekSqlServerdaCalisir()
    {
        using var uygulama = new SqlBasvuruTestUygulamasi();
        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var iptal = TestContext.Current.CancellationToken;
        await uygulama.HazirlaAsync(iptal);
        await KisitSemasiniDogrulaAsync(uygulama, iptal);

        var birinciNo = $"98{Random.Shared.Next(10000000, 99999999)}";
        var ikinciNo = $"98{Random.Shared.Next(10000000, 99999999)}";
        var ucuncuNo = $"98{Random.Shared.Next(10000000, 99999999)}";
        // TestKimligi'nin ClaimTypes.NameIdentifier değeri id-{öğrenciNo} biçimindedir.
        var birinciId = $"id-{birinciNo}";
        var ikinciId = $"id-{ikinciNo}";
        var ucuncuId = $"id-{ucuncuNo}";
        var komisyonNo = $"99{Random.Shared.Next(10000000, 99999999)}";
        var komisyonId = $"id-{komisyonNo}";
        int basvuruId;
        int belgeId;
        int dersId;
        int transkriptDersiId;
        int ikinciTaslakId;
        string basvuruNo;

        await using (var kapsam = uygulama.Services.CreateAsyncScope())
        {
            var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
            var simdi = DateTime.UtcNow;
            var sayacYili = (short)new TurkiyeSaatiSaglayici().GetLocalNow().Year;
            var oncekiSayac = await db.BasvuruNoSayaclari.Where(s => s.Yil == sayacYili)
                .Select(s => (int?)s.SonSira).SingleOrDefaultAsync(iptal) ?? 0;
            db.Users.AddRange(
                new Kullanici { Id = birinciId, UserName = birinciNo, NormalizedUserName = birinciNo, AdSoyad = "SQL Test Öğrencisi Bir" },
                new Kullanici { Id = ikinciId, UserName = ikinciNo, NormalizedUserName = ikinciNo, AdSoyad = "SQL Test Öğrencisi İki" },
                new Kullanici { Id = ucuncuId, UserName = ucuncuNo, NormalizedUserName = ucuncuNo, AdSoyad = "SQL Test Öğrencisi Üç" },
                new Kullanici { Id = komisyonId, UserName = komisyonNo, NormalizedUserName = komisyonNo, AdSoyad = "SQL Test Komisyon Üyesi" });
            db.OgrenciProfilleri.AddRange(Profil(birinciId, simdi), Profil(ikinciId, simdi), Profil(ucuncuId, simdi));
            await db.SaveChangesAsync(iptal);

            var basvurular = kapsam.ServiceProvider.GetRequiredService<BasvuruServisi>();
            var birinci = await basvurular.TaslakAcAsync(birinciId);
            var ikinci = await basvurular.TaslakAcAsync(ikinciId);
            Assert.NotEqual(birinci.BasvuruNo, ikinci.BasvuruNo);
            ikinciTaslakId = ikinci.Id;
            Assert.Equal(oncekiSayac + 2, await db.BasvuruNoSayaclari.Where(s => s.Yil == sayacYili)
                .Select(s => s.SonSira).SingleAsync(iptal));
            basvuruNo = birinci.BasvuruNo;
            basvuruId = birinci.Id;

            // Eksik başvurunun gönderimi taslak ve dönem/müfredat atamaları olmadan kalmalıdır.
            Assert.NotEmpty(await basvurular.GonderAsync(ikinci));
            var ikinciKayit = await db.MuafiyetBasvurulari.AsNoTracking().SingleAsync(b => b.Id == ikinci.Id, iptal);
            Assert.Equal(BasvuruDurumu.Taslak, ikinciKayit.Durum);
            Assert.Null(ikinciKayit.DonemId);
            Assert.Null(ikinciKayit.MufredatId);

            await basvurular.KayitBilgileriniKaydetAsync(birinci, "Test Üniversitesi", "Teknoloji Fakültesi / Bilgisayar Mühendisliği");
            var belgeler = kapsam.ServiceProvider.GetRequiredService<BelgeServisi>();
            var transkriptHatasi = await YukleTestPdfAsync(belgeler, birinci, BelgeTuru.Transkript, "transkript.pdf", iptal);
            var icerikHatasi = await YukleTestPdfAsync(belgeler, birinci, BelgeTuru.DersIcerigi, "ders-icerigi.pdf", iptal);
            Assert.Null(transkriptHatasi);
            Assert.Null(icerikHatasi);
            var icerikBelgesi = await db.Belgeler.SingleAsync(b => b.BasvuruId == birinci.Id && b.Tur == BelgeTuru.DersIcerigi, iptal);
            belgeId = icerikBelgesi.Id;

            var dersler = kapsam.ServiceProvider.GetRequiredService<DersServisi>();
            Assert.Null(await dersler.EkleAsync(birinci,
                new DersBilgisi("SQLT101", "Test Programlama", 3m, 5m, HarfNotu.CC, false, belgeId, 3)));
            transkriptDersiId = dersId = await db.TranskriptDersleri.Where(d => d.BasvuruId == birinci.Id).Select(d => d.Id).SingleAsync(iptal);
            await basvurular.TalebiKaydetAsync(birinci, MuafiyetTalebiTuru.TumUygunDersler, null, []);
            Assert.Empty(await basvurular.GonderAsync(birinci));

            var gonderilen = await db.MuafiyetBasvurulari.AsNoTracking().SingleAsync(b => b.Id == birinci.Id, iptal);
            Assert.Equal(BasvuruDurumu.Yeni, gonderilen.Durum);
            Assert.NotNull(gonderilen.DonemId);
            Assert.NotNull(gonderilen.MufredatId);
            Assert.NotNull(gonderilen.GonderilmeZamani);
            Assert.Equal(GirisTuru.Yks, gonderilen.KayitSekli);
            Assert.Equal(OgretimTuru.Normal, gonderilen.OgretimTuru);

            // Silinen taslak veritabanından ve kendi dosya deposundan kaldırılır; numara geriye alınmaz.
            var silinecek = await basvurular.TaslakAcAsync(ucuncuId);
            var silinecekPdfHatasi = await YukleTestPdfAsync(belgeler, silinecek, BelgeTuru.Transkript, "silinecek.pdf", iptal);
            Assert.Null(silinecekPdfHatasi);
            var silinecekBelge = await db.Belgeler.SingleAsync(b => b.BasvuruId == silinecek.Id, iptal);
            var dosyaYolu = Path.Combine(uygulama.BelgeKlasoru, silinecekBelge.DepoAdi);
            Assert.True(File.Exists(dosyaYolu));
            var silinecekId = silinecek.Id;
            await basvurular.TaslagiSilAsync(silinecek);
            Assert.False(await db.MuafiyetBasvurulari.AnyAsync(b => b.Id == silinecekId, iptal));
            Assert.True(await db.IslemKayitlari.AnyAsync(i => i.KullaniciId == ucuncuId
                && i.Tur == IslemTuru.TaslakSilindi && i.BasvuruId == null, iptal));
            Assert.False(File.Exists(dosyaYolu));
            Assert.Equal(oncekiSayac + 3, await db.BasvuruNoSayaclari.Where(s => s.Yil == sayacYili)
                .Select(s => s.SonSira).SingleAsync(iptal));
        }

        // AŞ2'nin ilk yazan komisyon işlemi: eşleştirme ve denetim kaydı aynı SQL transaction'ında kalıcılaşır.
        await using (var kapsam = uygulama.Services.CreateAsyncScope())
        {
            var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
            var beklenenSurum = await db.MuafiyetBasvurulari.AsNoTracking().Where(b => b.Id == basvuruId)
                .Select(b => b.SurumDamgasi).SingleAsync(iptal);
            var servis = kapsam.ServiceProvider.GetRequiredService<KomisyonDegerlendirmeServisi>();
            var gecersiz = await servis.EslestirmeKaydetAsync(basvuruId, beklenenSurum,
                new IslemYapan(komisyonId, komisyonNo, "KomisyonUyesi"),
                new EslestirmeTalebi(null, [], [], null), iptal);
            Assert.False(gecersiz.Basarili);
            var gonderim = await db.IslemKayitlari.AsNoTracking().SingleAsync(i => i.BasvuruId == basvuruId, iptal);
            Assert.Equal(IslemTuru.BasvuruGonderildi, gonderim.Tur);
            Assert.Equal(birinciId, gonderim.KullaniciId);
            Assert.Equal(BasvuruDurumu.Yeni,
                await db.MuafiyetBasvurulari.AsNoTracking().Where(b => b.Id == basvuruId).Select(b => b.Durum).SingleAsync(iptal));

            var sonuc = await servis.EslestirmeKaydetAsync(basvuruId, beklenenSurum,
                new IslemYapan(komisyonId, komisyonNo, "KomisyonUyesi"),
                new EslestirmeTalebi(null, [transkriptDersiId], [], MuafiyetKarari.MuafDegil), iptal);
            Assert.True(sonuc.Basarili, string.Join("; ", sonuc.Hatalar));
            Assert.NotNull(sonuc.YeniSurum);
            Assert.Equal(BasvuruDurumu.Inceleniyor,
                await db.MuafiyetBasvurulari.AsNoTracking().Where(b => b.Id == basvuruId).Select(b => b.Durum).SingleAsync(iptal));
            var kayit = await db.IslemKayitlari.AsNoTracking().SingleAsync(i => i.BasvuruId == basvuruId
                && i.Tur == IslemTuru.EslestirmeEklendi, iptal);
            Assert.Equal(IslemTuru.EslestirmeEklendi, kayit.Tur);
            Assert.Equal(komisyonId, kayit.KullaniciId);
            using var ayrinti = System.Text.Json.JsonDocument.Parse(kayit.Ayrinti);
            var eslestirmeId = await db.Eslestirmeler.Where(e => e.BasvuruId == basvuruId).Select(e => e.Id).SingleAsync(iptal);
            Assert.Equal(eslestirmeId, ayrinti.RootElement.GetProperty("islem").GetProperty("eslestirmeId").GetInt32());
        }

        // Aynı rowversion ile ikinci kez yazma çakışmalı; ne ikinci bir eşleştirme ne de denetim kaydı kalır.
        await using (var kapsam = uygulama.Services.CreateAsyncScope())
        {
            var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
            var servis = kapsam.ServiceProvider.GetRequiredService<KomisyonDegerlendirmeServisi>();
            var cakisma = await servis.EslestirmeKaydetAsync(basvuruId, new byte[8],
                new IslemYapan(komisyonId, komisyonNo, "KomisyonUyesi"),
                new EslestirmeTalebi(null, [transkriptDersiId], [], MuafiyetKarari.MuafDegil), iptal);
            Assert.False(cakisma.Basarili);
            Assert.Contains(KomisyonIslemKurallari.Cakisma, cakisma.Hatalar);
            Assert.Equal(2, await db.IslemKayitlari.CountAsync(i => i.BasvuruId == basvuruId, iptal));
            Assert.Single(await db.Eslestirmeler.AsNoTracking().Where(e => e.BasvuruId == basvuruId).ToListAsync(iptal));
        }

        // Not, tamamlama ve yeniden açma da sürüm denetimiyle işlem kaydını aynı SQL transaction'ında üretir.
        await using (var kapsam = uygulama.Services.CreateAsyncScope())
        {
            var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
            var servis = kapsam.ServiceProvider.GetRequiredService<KomisyonDegerlendirmeServisi>();
            var yapan = new IslemYapan(komisyonId, komisyonNo, "KomisyonUyesi");
            var surum = await db.MuafiyetBasvurulari.AsNoTracking().Where(b => b.Id == basvuruId)
                .Select(b => b.SurumDamgasi).SingleAsync(iptal);

            var not = await servis.KomisyonNotuKaydetAsync(basvuruId, " SQL test komisyon notu ", surum, yapan, iptal);
            Assert.True(not.Basarili, string.Join("; ", not.Hatalar));
            Assert.Equal("SQL test komisyon notu", await db.MuafiyetBasvurulari.AsNoTracking()
                .Where(b => b.Id == basvuruId).Select(b => b.KomisyonNotu).SingleAsync(iptal));

            await using var ayarKapsami = uygulama.Services.CreateAsyncScope();
            var ayarDb = ayarKapsami.ServiceProvider.GetRequiredService<IntibakDbContext>();
            var ayar = await ayarDb.BelgeAyarlari.SingleOrDefaultAsync(iptal);
            var oncekiIcerik = ayar?.Icerik;
            var baskan = new KomisyonImzasi("Prof. Dr.", "Sentetik Önceki Başkan", true, "onceki@example.test");
            var ilkAyar = new BelgeAyarlariIcerigi(BelgeSablonu.Varsayilan, [baskan]);
            if (ayar == null)
            {
                ayar = new BelgeAyari { Icerik = JsonSerializer.Serialize(ilkAyar) };
                ayarDb.BelgeAyarlari.Add(ayar);
            }
            else ayar.Icerik = JsonSerializer.Serialize(ilkAyar);

            KomisyonIslemSonucu tamamlama;
            try
            {
                await ayarDb.SaveChangesAsync(iptal);
                tamamlama = await servis.KarariTamamlaAsync(basvuruId, null, 1, not.YeniSurum!, yapan, iptal);
                Assert.True(tamamlama.Basarili, string.Join("; ", tamamlama.Hatalar));

                var yeniBaskan = baskan with { AdSoyad = "Sentetik Yeni Başkan", Eposta = "yeni@example.test" };
                ayar.Icerik = JsonSerializer.Serialize(ilkAyar with { Uyeler = [yeniBaskan] });
                await ayarDb.SaveChangesAsync(iptal);

                var karar = await db.MuafiyetBasvurulari.AsNoTracking().SingleAsync(b => b.Id == basvuruId, iptal);
                Assert.Equal(BasvuruDurumu.KararHazir, karar.Durum);
                Assert.Equal(0m, karar.MuafAkts);
                Assert.Equal((byte)1, karar.IntibakSinifi);
                Assert.Equal((byte)1, karar.IntibakYariyili);
                Assert.Equal(JsonSerializer.Serialize(ilkAyar.Uyeler), karar.KararImzalari);

                using var istek = new HttpRequestMessage(HttpMethod.Get, $"/Bolum/Basvurular/KararPdf/{basvuruId}");
                istek.Headers.Add(TestKimligi.NoBasligi, komisyonNo);
                istek.Headers.Add(TestKimligi.RolBasligi, Roller.KomisyonUyesi);
                using var yanit = await istemci.SendAsync(istek, iptal);
                Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
                using var pdf = PdfDocument.Open(await yanit.Content.ReadAsByteArrayAsync(iptal));
                var metin = string.Join('\n', pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)));
                Assert.Contains(baskan.AdSoyad, metin);
                Assert.DoesNotContain(yeniBaskan.AdSoyad, metin);
            }
            finally
            {
                if (oncekiIcerik == null) ayarDb.BelgeAyarlari.Remove(ayar);
                else ayar.Icerik = oncekiIcerik;
                await ayarDb.SaveChangesAsync(CancellationToken.None);
            }

            var yenidenAc = await servis.KarariYenidenAcAsync(basvuruId, tamamlama.YeniSurum!, yapan, iptal);
            Assert.True(yenidenAc.Basarili, string.Join("; ", yenidenAc.Hatalar));
            var yenidenAcik = await db.MuafiyetBasvurulari.AsNoTracking().SingleAsync(b => b.Id == basvuruId, iptal);
            Assert.Equal(BasvuruDurumu.Inceleniyor, yenidenAcik.Durum);
            Assert.Null(yenidenAcik.MuafAkts);
            Assert.Null(yenidenAcik.IntibakSinifi);
            Assert.Null(yenidenAcik.IntibakYariyili);
            Assert.Null(yenidenAcik.KararImzalari);

            var turler = await db.IslemKayitlari.AsNoTracking().Where(i => i.BasvuruId == basvuruId)
                .OrderBy(i => i.Id).Select(i => i.Tur).ToListAsync(iptal);
            Assert.Equal([IslemTuru.BasvuruGonderildi, IslemTuru.EslestirmeEklendi, IslemTuru.KomisyonNotuGirildi,
                IslemTuru.KararTamamlandi, IslemTuru.BelgeIndirildi, IslemTuru.KararYenidenAcildi], turler);
        }

        using var sahipIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/Belge/{basvuruId}?belgeId={belgeId}");
        sahipIstegi.Headers.Add(TestKimligi.NoBasligi, birinciNo);
        var sahipYaniti = await istemci.SendAsync(sahipIstegi, iptal);
        Assert.Equal(HttpStatusCode.OK, sahipYaniti.StatusCode);
        Assert.Equal("application/pdf", sahipYaniti.Content.Headers.ContentType?.MediaType);

        using (var dilekceIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/DilekcePdf/{basvuruId}"))
        {
            dilekceIstegi.Headers.Add(TestKimligi.NoBasligi, birinciNo);
            using var dilekceYaniti = await istemci.SendAsync(dilekceIstegi, iptal);
            Assert.Equal(HttpStatusCode.OK, dilekceYaniti.StatusCode);
            Assert.Equal("application/pdf", dilekceYaniti.Content.Headers.ContentType?.MediaType);
            Assert.Equal("attachment", dilekceYaniti.Content.Headers.ContentDisposition?.DispositionType);
            Assert.True(dilekceYaniti.Headers.CacheControl?.NoStore);
            Assert.Contains("nosniff", dilekceYaniti.Headers.GetValues("X-Content-Type-Options"));
            using var pdf = PdfDocument.Open(await dilekceYaniti.Content.ReadAsByteArrayAsync(iptal));
            var metin = string.Join('\n', pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)));
            Assert.Contains("SQL Test Öğrencisi Bir", metin);
            Assert.Contains("SQLT101", metin);
            Assert.Contains(birinciNo, metin);
            Assert.DoesNotContain(ikinciNo, metin);
            Assert.DoesNotContain("TASLAK ÖNİZLEME", metin);
        }
        using (var taslakDilekceIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/DilekcePdf/{ikinciTaslakId}"))
        {
            taslakDilekceIstegi.Headers.Add(TestKimligi.NoBasligi, ikinciNo);
            using var taslakDilekceYaniti = await istemci.SendAsync(taslakDilekceIstegi, iptal);
            Assert.Equal(HttpStatusCode.OK, taslakDilekceYaniti.StatusCode);
            Assert.Contains("taslak-", taslakDilekceYaniti.Content.Headers.ContentDisposition?.FileName);
            using var pdf = PdfDocument.Open(await taslakDilekceYaniti.Content.ReadAsByteArrayAsync(iptal));
            Assert.Contains("TASLAK ÖNİZLEME", ContentOrderTextExtractor.GetText(pdf.GetPage(1)));
        }
        using (var baskaDilekceIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/DilekcePdf/{basvuruId}"))
        {
            baskaDilekceIstegi.Headers.Add(TestKimligi.NoBasligi, ikinciNo);
            using var yanit = await istemci.SendAsync(baskaDilekceIstegi, iptal);
            Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        }
        using (var personelDilekceIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/DilekcePdf/{basvuruId}"))
        {
            personelDilekceIstegi.Headers.Add(TestKimligi.NoBasligi, komisyonNo);
            personelDilekceIstegi.Headers.Add(TestKimligi.RolBasligi, Roller.KomisyonUyesi);
            using var yanit = await istemci.SendAsync(personelDilekceIstegi, iptal);
            Assert.Equal(HttpStatusCode.Forbidden, yanit.StatusCode);
        }

        using var taslakSahipIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/Duzenle/{ikinciTaslakId}");
        taslakSahipIstegi.Headers.Add(TestKimligi.NoBasligi, ikinciNo);
        var taslakSahipYaniti = await istemci.SendAsync(taslakSahipIstegi, iptal);
        Assert.Equal(HttpStatusCode.OK, taslakSahipYaniti.StatusCode);

        using var baskaBasvuruIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/Duzenle/{ikinciTaslakId}");
        baskaBasvuruIstegi.Headers.Add(TestKimligi.NoBasligi, birinciNo);
        var baskaBasvuruYaniti = await istemci.SendAsync(baskaBasvuruIstegi, iptal);
        Assert.Equal(HttpStatusCode.NotFound, baskaBasvuruYaniti.StatusCode);

        using var baskaDersIstegi = new HttpRequestMessage(HttpMethod.Get,
            $"/Ogrenci/Basvurularim/DersDuzenle/{basvuruId}?dersId={dersId}");
        baskaDersIstegi.Headers.Add(TestKimligi.NoBasligi, ikinciNo);
        var baskaDersYaniti = await istemci.SendAsync(baskaDersIstegi, iptal);
        Assert.Equal(HttpStatusCode.NotFound, baskaDersYaniti.StatusCode);

        using var digerIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Ogrenci/Basvurularim/Belge/{basvuruId}?belgeId={belgeId}");
        digerIstegi.Headers.Add(TestKimligi.NoBasligi, ikinciNo);
        var digerYaniti = await istemci.SendAsync(digerIstegi, iptal);
        Assert.Equal(HttpStatusCode.NotFound, digerYaniti.StatusCode);
        using var personelIstegi = new HttpRequestMessage(HttpMethod.Get, $"/Bolum/Basvurular/Belge/{basvuruId}?belgeId={belgeId}");
        personelIstegi.Headers.Add(TestKimligi.NoBasligi, komisyonNo);
        personelIstegi.Headers.Add(TestKimligi.RolBasligi, Roller.KomisyonUyesi);
        using var personelYaniti = await istemci.SendAsync(personelIstegi, iptal);
        Assert.Equal(HttpStatusCode.OK, personelYaniti.StatusCode);
        await using (var kapsam = uygulama.Services.CreateAsyncScope())
        {
            var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
            var indirenler = await db.IslemKayitlari.Where(i => i.BasvuruId == basvuruId && i.Tur == IslemTuru.BelgeIndirildi)
                .OrderBy(i => i.Id).Select(i => i.KullaniciId).ToListAsync(iptal);
            Assert.Equal([komisyonId, birinciId, komisyonId], indirenler); // ilki komisyon kararı PDF'i
        }
        Assert.StartsWith("M-", basvuruNo);
        await HesapDenetiminiDogrulaAsync(uygulama, iptal);
        await OgrenciListesiniDogrulaAsync(uygulama, iptal);
        await Intibak.Tests.Panel.SqlKomisyonWebAkisi.DogrulaAsync(istemci, basvuruId, ikinciTaslakId,
            transkriptDersiId, komisyonNo, iptal);
    }

    private static async Task OgrenciListesiniDogrulaAsync(SqlBasvuruTestUygulamasi uygulama, CancellationToken iptal)
    {
        await using var kapsam = uygulama.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var servis = kapsam.ServiceProvider.GetRequiredService<OgrenciListesiServisi>();
        var no = $"96{Random.Shared.Next(10000000, 99999999)}";
        var eposta = $"{no}@ogrenci.example.test";
        var csv = $"OgrenciNo;AdSoyad;Eposta\n{no};Sentetik Liste Öğrencisi;{eposta}";
        var sonKayit = await db.IslemKayitlari.MaxAsync(i => i.Id, iptal);

        var onizleme = await servis.AktarAsync(new StringReader(csv), uygula: false);
        Assert.Empty(onizleme.Hatalar);
        Assert.Equal(1, onizleme.Sonuc!.Eklenen);
        Assert.Null(await servis.EpostaIleBulAsync(eposta, iptal));
        Assert.Empty(await db.IslemKayitlari.Where(i => i.Id > sonKayit).ToListAsync(iptal));

        var uygulanan = await servis.AktarAsync(new StringReader(csv), uygula: true);
        Assert.Equal(onizleme.Sonuc, uygulanan.Sonuc);
        Assert.Equal(no, (await servis.EpostaIleBulAsync(eposta.ToUpperInvariant(), iptal))?.OgrenciNo);
        Assert.Null(await servis.EpostaIleBulAsync("listede-yok@ogrenci.example.test", iptal));
        var tekrar = await servis.AktarAsync(new StringReader(csv), uygula: true);
        Assert.False(tekrar.Sonuc!.DegisiklikVar);

        var hatali = await servis.AktarAsync(new StringReader(csv.Replace("@ogrenci.example.test", "@dis.example.test")), uygula: true);
        Assert.NotEmpty(hatali.Hatalar);
        Assert.NotNull(await servis.EpostaIleBulAsync(eposta, iptal));
        var kayit = await db.IslemKayitlari.AsNoTracking().SingleAsync(i => i.Id > sonKayit, iptal);
        Assert.Equal(IslemTuru.OgrenciListesiGuncellendi, kayit.Tur);
        Assert.DoesNotContain(eposta, kayit.Ayrinti);

        await using var ikinciKapsam = uygulama.Services.CreateAsyncScope();
        var ikinciServis = ikinciKapsam.ServiceProvider.GetRequiredService<OgrenciListesiServisi>();
        var yeniListe = "OgrenciNo;AdSoyad;Eposta\n01000;Yeni Liste Öğrencisi;yeni@ogrenci.example.test";
        var kullaniciSayisi = await db.Users.CountAsync(iptal);
        var basvuruSayisi = await db.MuafiyetBasvurulari.CountAsync(iptal);
        var degisim = await ikinciServis.AktarAsync(new StringReader(yeniListe), uygula: true);
        Assert.Equal(new OgrenciListesiSonucu(1, 0, 1, 1), degisim.Sonuc);
        Assert.Null(await servis.EpostaIleBulAsync(eposta, iptal));
        Assert.NotNull(await servis.EpostaIleBulAsync("yeni@ogrenci.example.test", iptal));
        Assert.Equal(kullaniciSayisi, await db.Users.CountAsync(iptal));
        Assert.Equal(basvuruSayisi, await db.MuafiyetBasvurulari.CountAsync(iptal));
    }

    private static async Task HesapDenetiminiDogrulaAsync(SqlBasvuruTestUygulamasi uygulama, CancellationToken iptal)
    {
        var no = $"97{Random.Shared.Next(10000000, 99999999)}";
        var parola = BellekKimlikUygulamasi.TestParolasi;
        await using var kapsam = uygulama.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var sonKayit = await db.IslemKayitlari.MaxAsync(i => i.Id, iptal);
        var hesaplar = kapsam.ServiceProvider.GetRequiredService<PersonelHesapServisi>();
        var ekleme = await hesaplar.EkleAsync(no, "SQL Test Denetim Personeli", Roller.BolumBaskani, parola);
        Assert.True(ekleme.Basarili, string.Join(", ", ekleme.Iletiler));
        var degisim = await hesaplar.RolDegistirAsync(no, Roller.KomisyonUyesi);
        Assert.True(degisim.Basarili, string.Join(", ", degisim.Iletiler));
        Assert.True((await hesaplar.RolDegistirAsync(no, Roller.KomisyonUyesi)).Basarili);

        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        using var hatali = await BellekKimlikUygulamasi.GirisYapAsync(istemci, no, "Sentetik-hatali-parola");
        Assert.Equal(HttpStatusCode.OK, hatali.StatusCode);
        using var giris = await BellekKimlikUygulamasi.GirisYapAsync(istemci, no, parola);
        Assert.Equal(HttpStatusCode.Redirect, giris.StatusCode);
        var sayfa = await istemci.GetStringAsync("/Bolum", iptal);
        var cikisFormu = System.Text.RegularExpressions.Regex.Match(sayfa,
            """<form[^>]*action="/Hesap/Cikis"[^>]*>(.*?)</form>""", System.Text.RegularExpressions.RegexOptions.Singleline);
        var belirtec = System.Text.RegularExpressions.Regex.Match(cikisFormu.Value,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(belirtec.Success, "Çıkış formunun doğrulama belirteci bulunamadı.");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(belirtec.Groups[1].Value),
        });
        using var cikis = await istemci.PostAsync("/Hesap/Cikis", form, iptal);
        Assert.Equal(HttpStatusCode.Redirect, cikis.StatusCode);

        var kayitlar = await db.IslemKayitlari.AsNoTracking().Where(i => i.Id > sonKayit).OrderBy(i => i.Id).ToListAsync(iptal);
        Assert.Equal([IslemTuru.PersonelHesabiOlusturuldu, IslemTuru.PersonelRoluDegistirildi,
            IslemTuru.GirisBasarisiz, IslemTuru.GirisBasarili, IslemTuru.Cikis], kayitlar.Select(i => i.Tur));
        Assert.All(kayitlar.Take(2), kayit =>
        {
            Assert.Null(kayit.KullaniciId);
            Assert.Equal("Konsol", kayit.Rol);
        });
        Assert.Null(kayitlar[2].KullaniciId);
        Assert.Equal(kayitlar[3].KullaniciId, kayitlar[4].KullaniciId);
        Assert.Equal(no, kayitlar[4].KullaniciAdi);
        Assert.All(kayitlar, kayit => Assert.DoesNotContain(parola, kayit.Ayrinti));
    }

    private static OgrenciProfili Profil(string kullaniciId, DateTime simdi) => new()
    {
        KullaniciId = kullaniciId,
        CepTelefonu = "5551234567",
        GirisTuru = GirisTuru.Yks,
        GirisYili = 2024,
        OgretimTuru = OgretimTuru.Normal,
        GuncellenmeZamani = simdi,
    };

    private static async Task KisitSemasiniDogrulaAsync(SqlBasvuruTestUygulamasi uygulama, CancellationToken iptal)
    {
        await using var kapsam = uygulama.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var modeldekiAdlar = db.GetService<IDesignTimeModel>().Model.GetEntityTypes()
            .SelectMany(varlik => varlik.GetCheckConstraints().Select(kisit => kisit.Name))
            .ToHashSet(StringComparer.Ordinal);
        await db.Database.OpenConnectionAsync(iptal);
        var connection = db.Database.GetDbConnection();
        await using var komut = connection.CreateCommand();
        komut.CommandText = """
            SELECT [cc].[name], [cc].[is_disabled], [cc].[is_not_trusted]
            FROM [sys].[check_constraints] AS [cc]
            INNER JOIN [sys].[tables] AS [t] ON [t].[object_id] = [cc].[parent_object_id]
            WHERE [t].[schema_id] = SCHEMA_ID(N'dbo') AND [t].[name] NOT LIKE N'AspNet%';
            """;
        await using var reader = await komut.ExecuteReaderAsync(iptal);
        var veritabanindakiAdlar = new HashSet<string>(StringComparer.Ordinal);
        while (await reader.ReadAsync(iptal))
        {
            veritabanindakiAdlar.Add(reader.GetString(0));
            Assert.False(reader.GetBoolean(1), $"{reader.GetString(0)} devre dışı olmamalı.");
            Assert.False(reader.GetBoolean(2), $"{reader.GetString(0)} doğrulanmış olmalı.");
        }

        Assert.NotEmpty(modeldekiAdlar);
        Assert.Equal(modeldekiAdlar.Order(StringComparer.Ordinal), veritabanindakiAdlar.Order(StringComparer.Ordinal));
        await reader.DisposeAsync();

        await using var denetim = connection.CreateCommand();
        denetim.CommandText = "DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS;";
        await using var ihlaller = await denetim.ExecuteReaderAsync(iptal);
        Assert.False(await ihlaller.ReadAsync(iptal), "Test veritabanında ihlal edilmiş CHECK veya FOREIGN KEY bulunmamalı.");
    }

    private static Task<string?> YukleTestPdfAsync(BelgeServisi belgeler, MuafiyetBasvurusu basvuru, BelgeTuru tur, string ad,
        CancellationToken iptal)
    {
        var pdf = System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\n%%EOF\n");
        return belgeler.YukleAsync(basvuru, tur, ad, pdf.Length, () => new MemoryStream(pdf, writable: false), iptal);
    }
}
