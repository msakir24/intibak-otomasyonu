using System.Net;
using System.Text.RegularExpressions;
using Intibak.Tests.Basvuru;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Komisyon;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Intibak.Tests.Panel;

[Collection("Intibak SQL Server")]
public class SqlYazismaTestleri
{
    [SqlServerFact]
    public async Task UcBasvuruTekUstYazidaBirlesirVeGonderimKaliciOlur()
    {
        var ct = TestContext.Current.CancellationToken;
        using var app = new SqlBasvuruTestUygulamasi();
        var saat = new TestSaati();
        using var tarihliApp = app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<TimeProvider>(saat)));
        using var client = tarihliApp.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await app.HazirlaAsync(ct);
        await using var scope = tarihliApp.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var no = $"99{Random.Shared.Next(10000000, 99999999)}";
        var sayi = $"E-{no}";
        var donem = await db.Donemler.FirstOrDefaultAsync(d => d.AkademikYil == 2024 && d.Tur == DonemTuru.Guz, ct)
            ?? new Donem { AkademikYil = 2024, Tur = DonemTuru.Guz };
        var mufredat = new Intibak.Web.Domain.Mufredat { Ad = $"Sentetik yazışma {no}", ProgramAkts = 240, OlusturulmaZamani = saat.Utc.UtcDateTime };
        var uye = new Kullanici { Id = $"id-{no}", UserName = no, AdSoyad = "Test Üye" };
        db.Users.Add(uye);
        var grup = Enumerable.Range(1, 3).Select(i => new MuafiyetBasvurusu
        {
            BasvuruNo = $"T-{no}-{i}", OgrenciKullaniciId = $"{no}-{i}",
            Ogrenci = new Kullanici { Id = $"{no}-{i}", UserName = $"{no}{i}", AdSoyad = $"Işıl Test {i}" },
            Donem = donem, Mufredat = mufredat, Durum = BasvuruDurumu.KararHazir, GonderilmeZamani = saat.Utc.UtcDateTime,
            GeldigiUniversite = "Üniversite", GeldigiFakulteProgram = "Bilgisayar",
            KayitSekli = GirisTuru.Yks, OgretimTuru = OgretimTuru.Normal,
            TalepTuru = MuafiyetTalebiTuru.TumUygunDersler, KararTamamlanmaZamani = saat.Utc.UtcDateTime,
            KararTamamlayanKullaniciId = uye.Id, MuafAkts = 0, IntibakSinifi = 1, IntibakYariyili = 1,
            SinifElleGirildi = false
        }).ToArray();
        db.MuafiyetBasvurulari.AddRange(grup);
        await db.SaveChangesAsync(ct);
        var ids = grup.Select(b => b.Id).ToArray();
        var donemId = donem.Id;
        var yol = $"/Bolum/Yazilar?donem={donemId}";
        var html = await Oku(yol);
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.NotEmpty(token);
        string[] Secimler(string sayfa) => ids.Select(id =>
            Regex.Match(sayfa, $"value=\"({id}:[A-F0-9]+)\"").Groups[1].Value).ToArray();
        var eski = Secimler(html);
        var tarih = "2024-12-10";
        await Kaydet("Gelen", ids.Select(i => i.ToString()), ("sayi", sayi), ("tarih", tarih));
        db.ChangeTracker.Clear();
        var gelen = await db.GelenYazilar.AsNoTracking().Include(y => y.Basvurular).SingleAsync(y => y.Sayi == sayi, ct);
        Assert.Equal(3, gelen.Basvurular.Count);
        Assert.Contains(sayi, await Oku($"/Bolum/Basvurular?donem={donemId}&ara={sayi}"));
        var duzenle = await Oku(yol + $"&duzenle={gelen.Id}");
        Assert.Contains(Convert.ToHexString(gelen.Surum), duzenle);
        var yeniSayi = sayi + "-A";
        await Kaydet("Gelen", ids.Take(2).Select(i => i.ToString()), ("id", gelen.Id.ToString()),
            ("sayi", yeniSayi), ("tarih", tarih), ("surum", Convert.ToHexString(gelen.Surum)));
        var duzeltilen = await db.GelenYazilar.AsNoTracking().Include(y => y.Basvurular).SingleAsync(y => y.Id == gelen.Id, ct);
        Assert.Equal(2, duzeltilen.Basvurular.Count);
        Assert.Equal(yeniSayi, duzeltilen.Sayi);
        await Kaydet("Gelen", [ids[2].ToString()], ("sayi", yeniSayi), ("tarih", tarih));
        Assert.Null(await db.MuafiyetBasvurulari.Where(b => b.Id == ids[2]).Select(b => b.GelenYaziId).SingleAsync(ct));
        await Kaydet("Gelen", ids.Select(i => i.ToString()), ("id", gelen.Id.ToString()),
            ("sayi", sayi), ("tarih", tarih), ("surum", Convert.ToHexString(duzeltilen.Surum)));
        gelen = await db.GelenYazilar.AsNoTracking().SingleAsync(y => y.Id == gelen.Id, ct);
        var secim = Secimler(await Oku(yol));
        Assert.All(secim, v => Assert.NotEmpty(v));
        Assert.Contains("Yeniden incelemeye aç", await Oku($"/Bolum/Basvurular/Ayrinti/{ids[0]}"));
        (string, string)[] alanlar = [("toplanti", tarih), ("saat", "11:15"), ("tarih", "2024-12-11")];

        // Dönem kapandığında aynı kayıtlar, geçerli CSRF ve sürüm bilgileriyle dahi değiştirilemez.
        saat.Utc = new(2025, 2, 1, 9, 0, 0, TimeSpan.Zero);
        var arsivListe = await Oku($"/Bolum/Basvurular?donem={donemId}&ara={sayi}");
        Assert.Contains("Arşiv dönemi", arsivListe);
        Assert.DoesNotContain("Öğrenci adına başvuru", arsivListe);
        var arsivYazi = await Oku(yol);
        Assert.Contains("Arşiv dönemi", arsivYazi);
        Assert.DoesNotContain("Yazıyı düzenle", arsivYazi);
        Assert.DoesNotContain("Üst yazı hazırla", arsivYazi);
        using (var duzenleYaniti = await client.SendAsync(Istek(yol + $"&duzenle={gelen.Id}"), ct))
            Assert.Equal(HttpStatusCode.NotFound, duzenleYaniti.StatusCode);
        await KaydetDurum("Gelen", ids.Select(i => i.ToString()), HttpStatusCode.NotFound,
            ("id", gelen.Id.ToString()), ("sayi", "ARŞİV-DEĞİŞMEZ"), ("tarih", tarih), ("surum", Convert.ToHexString(gelen.Surum)));
        await KaydetDurum("Hazirla", secim, HttpStatusCode.NotFound, alanlar);
        var arsivAyrinti = await Oku($"/Bolum/Basvurular/Ayrinti/{ids[0]}");
        Assert.Contains("Arşiv dönemi", arsivAyrinti);
        Assert.DoesNotContain("Yeniden incelemeye aç", arsivAyrinti);
        Assert.Contains("Kararı indir (PDF)", arsivAyrinti);
        Assert.Contains("Kararı indir (Excel)", arsivAyrinti);
        var surumDamgasi = Convert.ToBase64String(Convert.FromHexString(secim[0].Split(':')[1]));
        foreach (var eylem in new[] { "EslestirmeKaydet", "EslestirmeSil", "KararGir", "KomisyonNotuKaydet", "KarariTamamla", "KarariYenidenAc" })
        {
            using var istek = Istek($"/Bolum/Basvurular/{eylem}/{ids[0]}");
            istek.Method = HttpMethod.Post;
            istek.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["SurumDamgasi"] = surumDamgasi,
            });
            using var sonuc = await client.SendAsync(istek, ct);
            Assert.Equal(HttpStatusCode.NotFound, sonuc.StatusCode);
        }
        await using (var arsivKapsami = tarihliApp.Services.CreateAsyncScope())
        {
            var komisyon = arsivKapsami.ServiceProvider.GetRequiredService<KomisyonIslemi>();
            var sonuc = await komisyon.CalistirAsync(ids[0], Convert.FromBase64String(surumDamgasi),
                new IslemYapan(uye.Id, no, Roller.KomisyonUyesi), _ => true,
                (_, _) => throw new InvalidOperationException("Arşiv kaydında değişiklik çalıştırılamaz."), ct);
            Assert.Contains(KomisyonIslemKurallari.ArsivDonemi, sonuc.Hatalar);

            var yazisma = arsivKapsami.ServiceProvider.GetRequiredService<YazismaServisi>();
            var aktor = new DenetimAktoru(uye.Id, no, Roller.KomisyonUyesi);
            Assert.Contains("Arşiv dönemi", await yazisma.GelenAsync(donemId, gelen.Id, Convert.ToHexString(gelen.Surum),
                sayi, new DateOnly(2024, 12, 10), ids, aktor, ct));
            Assert.Contains("Arşiv dönemi", await yazisma.HazirlaAsync(donemId, new(2024, 12, 11), new(2024, 12, 10),
                new TimeOnly(11, 15), secim, aktor, ct));
        }
        using (var csv = await client.SendAsync(Istek($"/Bolum/Basvurular/Csv?donem={donemId}"), ct))
            Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal(sayi, await db.GelenYazilar.Where(y => y.Id == gelen.Id).Select(y => y.Sayi).SingleAsync(ct));
        Assert.False(await db.MuafiyetBasvurulari.AnyAsync(b => ids.Contains(b.Id) && b.UstYaziId != null, ct));
        saat.Utc = new(2024, 12, 16, 9, 0, 0, TimeSpan.Zero);

        await Kaydet("Hazirla", eski, alanlar);
        Assert.False(await db.MuafiyetBasvurulari.AnyAsync(b => ids.Contains(b.Id) && b.UstYaziId != null, ct));
        await Kaydet("Hazirla", secim, alanlar);
        var ust = await db.UstYazilar.AsNoTracking().Include(y => y.Basvurular)
            .SingleAsync(y => y.Basvurular.Any(b => ids.Contains(b.Id)), ct);
        Assert.Equal(3, ust.Basvurular.Count);
        Assert.All(ust.Basvurular, b => Assert.Equal(BasvuruDurumu.UstYaziHazir, b.Durum));
        var adres = $"/Bolum/Yazilar/Pdf/{ust.Id}";
        using var yanit = await client.SendAsync(Istek(adres), ct);
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.True(yanit.Headers.CacheControl?.NoStore);
        Assert.Equal("application/pdf", yanit.Content.Headers.ContentType?.MediaType);
        var veri = await yanit.Content.ReadAsByteArrayAsync(ct);
        using var pdf = PdfDocument.Open(veri);
        var sayfalar = pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)).ToArray();
        Assert.Equal(4, sayfalar.Length);
        Assert.Contains("3 komisyon kararı", sayfalar[0]);
        Assert.Single(Regex.Matches(sayfalar[0], sayi));
        foreach (var b in grup) Assert.Contains(sayfalar.Skip(1), s => s.Contains(b.BasvuruNo));
        Assert.True(await db.IslemKayitlari.AnyAsync(k => k.KullaniciId == uye.Id && k.Tur == IslemTuru.BelgeIndirildi
            && k.Ayrinti.Contains("UstYaziPdf"), ct));
        saat.Utc = new(2025, 2, 1, 9, 0, 0, TimeSpan.Zero);
        Assert.DoesNotContain("Gönderildi olarak işaretle", await Oku(yol));
        await KaydetDurum("Gonderildi", [], HttpStatusCode.NotFound, ("id", ust.Id.ToString()), ("onay", "true"));
        await using (var arsivKapsami = tarihliApp.Services.CreateAsyncScope())
        {
            var yazisma = arsivKapsami.ServiceProvider.GetRequiredService<YazismaServisi>();
            Assert.Contains("Arşiv dönemi", await yazisma.GonderildiAsync(donemId, ust.Id,
                new DenetimAktoru(uye.Id, no, Roller.KomisyonUyesi), ct));
        }
        Assert.Null(await db.UstYazilar.Where(y => y.Id == ust.Id).Select(y => y.Gonderildi).SingleAsync(ct));
        using (var arsivPdf = await client.SendAsync(Istek(adres), ct))
        {
            Assert.Equal(HttpStatusCode.OK, arsivPdf.StatusCode);
            Assert.Equal(veri, await arsivPdf.Content.ReadAsByteArrayAsync(ct));
        }
        using (var arsivKarar = await client.SendAsync(Istek($"/Bolum/Basvurular/KararPdf/{ids[0]}"), ct))
            Assert.Equal(HttpStatusCode.OK, arsivKarar.StatusCode);
        saat.Utc = new(2024, 12, 16, 9, 0, 0, TimeSpan.Zero);
        await Kaydet("Gelen", ids.Select(i => i.ToString()), ("id", gelen.Id.ToString()),
            ("sayi", "DEĞİŞMEZ"), ("tarih", tarih), ("surum", Convert.ToHexString(gelen.Surum)));
        Assert.Equal(sayi, await db.GelenYazilar.Where(y => y.Id == gelen.Id).Select(y => y.Sayi).SingleAsync(ct));
        await Kaydet("Gonderildi", [], ("id", ust.Id.ToString()), ("onay", "true"));
        await Kaydet("Gonderildi", [], ("id", ust.Id.ToString()), ("onay", "true"));
        Assert.Equal(3, await db.MuafiyetBasvurulari.CountAsync(b => b.UstYaziId == ust.Id &&
            b.Durum == BasvuruDurumu.DekanligaGonderildi, ct));
        Assert.Equal(1, await db.IslemKayitlari.CountAsync(k => k.KullaniciId == uye.Id && k.Tur == IslemTuru.DekanligaGonderildi, ct));
        using var tekrar = await client.SendAsync(Istek(adres), ct);
        Assert.Equal(veri, await tekrar.Content.ReadAsByteArrayAsync(ct));
        using var karar = await client.SendAsync(Istek($"/Bolum/Basvurular/KararPdf/{ids[0]}"), ct);
        Assert.Equal(HttpStatusCode.OK, karar.StatusCode);

        HttpRequestMessage Istek(string adres)
        {
            var istek = new HttpRequestMessage(HttpMethod.Get, adres);
            istek.Headers.Add(TestKimligi.NoBasligi, no);
            istek.Headers.Add(TestKimligi.RolBasligi, Roller.KomisyonUyesi);
            return istek;
        }

        async Task<string> Oku(string adres)
        {
            using var yanit = await client.SendAsync(Istek(adres), ct);
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            return WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(ct));
        }

        async Task Kaydet(string eylem, IEnumerable<string> secimler, params (string, string)[] alan)
            => await KaydetDurum(eylem, secimler, HttpStatusCode.Redirect, alan);

        async Task KaydetDurum(string eylem, IEnumerable<string> secimler, HttpStatusCode durum, params (string, string)[] alan)
        {
            var form = new List<KeyValuePair<string, string>> { new("donem", donemId.ToString()), new("__RequestVerificationToken", token) };
            foreach (var (ad, deger) in alan) form.Add(new(ad, deger));
            foreach (var s in secimler) form.Add(new("secim", s));
            using var istek = Istek("/Bolum/Yazilar/" + eylem);
            istek.Method = HttpMethod.Post;
            istek.Content = new FormUrlEncodedContent(form);
            using var sonuc = await client.SendAsync(istek, ct);
            Assert.Equal(durum, sonuc.StatusCode);
        }
    }

    private sealed class TestSaati : TimeProvider
    {
        public DateTimeOffset Utc { get; set; } = new(2024, 12, 16, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Utc;
    }
}
