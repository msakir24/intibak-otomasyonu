using System.Text;
using Intibak.Tests.Basvuru;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.YazOkulu;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.YazOkulu;

/// <summary>
/// Yaz okulu servislerinin gerçek SQL Server'daki uçtan uca akışı (kabul testleri 8 ve 9). Yalnızca test veritabanı bağlantısı
/// tanımlıysa çalışır. Üniversite, program, puan ve öğrenci sentetiktir; sonunda dönem ve başvuru silinir, denetim kayıtları kalır.
/// </summary>
[Collection("Intibak SQL Server")]
public sealed class SqlYazOkuluAkisTestleri
{
    [SqlServerFact]
    public async Task BasvuruGorusYayinVeListeGercekSqlServerdaCalisir()
    {
        var ct = TestContext.Current.CancellationToken;
        using var temel = new SqlBasvuruTestUygulamasi();
        var posta = new SahtePosta();
        using var app = temel.WithWebHostBuilder(b =>
        {
            b.UseSetting(YazOkuluModulu.EtkinlikAnahtari, "true");
            b.UseSetting("YazOkulu:BolumProgramKodu:Yks", "SNT-KENDI");
            b.ConfigureTestServices(s => s.AddSingleton<ISonucPostasi>(posta));
        });
        await temel.HazirlaAsync(ct);
        await using var kapsam = app.Services.CreateAsyncScope();
        var s = kapsam.ServiceProvider;
        var db = s.GetRequiredService<IntibakDbContext>();
        var basvurular = s.GetRequiredService<YazOkuluBasvuruServisi>();
        var gorusler = s.GetRequiredService<YazOkuluGorusServisi>();
        var donemler = s.GetRequiredService<YazOkuluDonemServisi>();
        var osym = s.GetRequiredService<OsymTabanPuanServisi>();

        var son = Random.Shared.Next(1000000, 9999999);
        var ogrenci = new Kullanici { Id = $"yo-ogr-{son}", UserName = $"23{son}", AdSoyad = "Sentetik Öğrenci", Email = $"yo{son}@example.test" };
        var uye = new Kullanici { Id = $"yo-uye-{son}", UserName = $"97{son}", AdSoyad = "Sentetik Üye" };
        var aktor = new DenetimAktoru(uye.Id, uye.UserName, Roller.KomisyonBaskani);
        var mufredatId = await db.Mufredatlar.Where(m => m.Gecerli).Select(m => m.Id).SingleAsync(ct);
        var ders = new Ders { MufredatId = mufredatId, Kod = $"YO{son}", Ad = "Sentetik Ders", Kredi = 3, Akts = 5, Yariyil = 3, OgretimDiliId = 1, Tur = DersTuru.Zorunlu };
        db.AddRange(ogrenci, uye, ders,
            new OgrenciProfili { KullaniciId = ogrenci.Id, CepTelefonu = "05000000000", GirisTuru = GirisTuru.Yks, GirisYili = 2023, OgretimTuru = OgretimTuru.Normal });
        await db.SaveChangesAsync(ct);

        var yil = (short)DateTime.Now.Year;
        int? donemId = null;
        try
        {
            Assert.Null(await donemler.AcAsync(yil, aktor, ct));
            donemId = (await basvurular.AcikDonemAsync(ct))!.Id;

            var (b, hata) = await basvurular.TaslakAcAsync(ogrenci.Id, ct);
            Assert.Null(hata);
            Assert.Equal(b!.Id, (await basvurular.TaslakAcAsync(ogrenci.Id, ct)).Basvuru!.Id);
            Assert.Null(b.KendiTabanPuani);

            // İkinci yükleme öncekini etkin dışı bırakır; puan yalnızca etkin tablodan okunur.
            Assert.True((await osym.YukleAsync(2023, OsymSinavi.Yks, "a.csv", Csv(500), aktor, ct)).Basarili);
            Assert.True((await osym.YukleAsync(2023, OsymSinavi.Yks, "b.csv", Csv(300), aktor, ct)).Basarili);
            Assert.Equal(1, await db.OsymTabanPuanTablolari.CountAsync(t => t.Yil == 2023 && t.Sinav == OsymSinavi.Yks && t.Etkin, ct));

            Assert.Empty(await basvurular.GenelBilgileriKaydetAsync(b, YazOkuluTestVerisi.Genel(), ct));
            var program = Assert.Single(await basvurular.ProgramAraAsync(b, "sentetik karşı", ct));
            Assert.Empty(await basvurular.KartKaydetAsync(b, null, YazOkuluTestVerisi.Girdi() with { DersId = ders.Id, OsymProgramPuaniId = program.Id }, ct));
            Assert.Single(await basvurular.KartKaydetAsync(b, null, YazOkuluTestVerisi.Girdi() with { DersId = ders.Id }, ct)); // aynı ders
            Assert.Contains(await basvurular.GonderAsync(b.Id, ct), e => e.Contains("transkript"));

            b = (await basvurular.GetirAsync(b.Id, ct))!;
            var pdf = Encoding.ASCII.GetBytes("%PDF-1.4 sentetik");
            Assert.Null(await s.GetRequiredService<YazOkuluBelgeServisi>().YukleAsync(b, BelgeTuru.Transkript, "transkript.pdf", pdf.Length, () => new MemoryStream(pdf), ct));
            Assert.Empty(await basvurular.GonderAsync(b.Id, ct));

            b = (await gorusler.GetirAsync(b.Id, ct))!;
            Assert.Equal((300m, 310m), (b.KendiTabanPuani, b.Kartlar.Single().KarsiTabanPuani));
            Assert.NotEmpty((await donemler.YayinlaAsync(donemId.Value, aktor, ct)).Hatalar);

            var eskiSurum = b.SurumDamgasi;
            var kayit = await gorusler.GorusKaydetAsync(b.Id, eskiSurum, aktor, [new(b.Kartlar.Single().Id, YazOkuluGorusu.UygunDegil, "Sentetik gerekçe", false)], ct);
            Assert.True(kayit.Basarili);
            Assert.Equal([YazOkuluGorusKurallari.Cakisma], (await gorusler.TamamlaAsync(b.Id, eskiSurum, aktor, ct)).Hatalar);
            var tamam = await gorusler.TamamlaAsync(b.Id, kayit.YeniSurum!, aktor, ct);
            Assert.True(tamam.Basarili);

            Assert.Null(await donemler.KapatAsync(donemId.Value, aktor, ct));
            posta.HataVer = true;
            var yayin = await donemler.YayinlaAsync(donemId.Value, aktor, ct);
            Assert.True(yayin.Basarili); // e-posta hatası yayını geri almaz
            Assert.Equal(new EpostaGonderimSonucu(0, 1), yayin.Eposta);
            posta.HataVer = false;
            Assert.Equal(new EpostaGonderimSonucu(1, 0), await donemler.EpostalariGonderAsync(donemId.Value, ct));
            Assert.Equal(new EpostaGonderimSonucu(0, 0), await donemler.EpostalariGonderAsync(donemId.Value, ct));
            Assert.Equal(ogrenci.Email, Assert.Single(posta.Alicilar));

            db.ChangeTracker.Clear();
            var guncel = (await gorusler.GetirAsync(b.Id, ct))!;
            Assert.Equal([YazOkuluGorusKurallari.Yayinlandi], (await gorusler.YenidenAcAsync(b.Id, guncel.SurumDamgasi, aktor, ct)).Hatalar);
            Assert.NotNull(await donemler.AcAsync(yil, aktor, ct));

            var (dosya, _) = await s.GetRequiredService<YazOkuluSonucListesiServisi>().IndirAsync(donemId.Value, maskeli: true, ListeBicimi.Csv, aktor, ct);
            Assert.DoesNotContain(ogrenci.UserName, Encoding.UTF8.GetString(dosya!.Icerik));
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.YazOkuluBasvurulari.Where(x => x.OgrenciKullaniciId == ogrenci.Id).ExecuteDeleteAsync(CancellationToken.None);
            if (donemId is not null) await db.YazOkuluDonemleri.Where(d => d.Id == donemId).ExecuteDeleteAsync(CancellationToken.None);
        }

        static byte[] Csv(int kendiPuan) => Encoding.UTF8.GetBytes(
            "Program kodu;Üniversite;Üniversite türü;Fakülte / Yüksekokul;Program;Puan türü;Öğretim türü;Burs durumu;En küçük puan\r\n" +
            $"SNT-KENDI;Sentetik Kendi;Devlet;;Program K;SAY;Normal;;{kendiPuan}\r\n" +
            "SNT-KARSI;Sentetik Karşı;Devlet;;Program X;SAY;Normal;;310\r\n");
    }

    private sealed class SahtePosta : ISonucPostasi
    {
        public bool HataVer { get; set; }
        public List<string> Alicilar { get; } = [];
        public bool Hazir => true;

        public Task GonderAsync(string alici, string konu, string metin, CancellationToken iptal = default)
        {
            if (HataVer) throw new InvalidOperationException("Sentetik gönderim hatası");
            Alicilar.Add(alici);
            return Task.CompletedTask;
        }
    }
}
