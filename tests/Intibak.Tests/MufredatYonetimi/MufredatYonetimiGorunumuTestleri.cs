using MufredatVarligi = Intibak.Web.Domain.Mufredat;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.ViewModels;

namespace Intibak.Tests.MufredatYonetimi;

/// <summary>
/// Bölüm paneli müfredat ekranlarının modelleri. Yalnızca bellekteki sentetik verilerle; veritabanı kullanılmaz
/// (servis sorguları ayrı testlerde, model kurma burada).
/// </summary>
public class MufredatYonetimiGorunumuTestleri
{
    private static readonly Dictionary<int, string> Diller = new() { [1] = "Türkçe", [2] = "İngilizce" };
    private static readonly Dictionary<int, string> HavuzTurleri = new() { [1] = "Teknik", [2] = "Sosyal" };

    private static MufredatListeKaydi Kayit(int id, string ad, bool gecerli, DateTime zaman, decimal? akts = null) =>
        new(id, ad, gecerli, akts, zaman, DersSayisi: 10 + id, HavuzSayisi: id);

    // ---- Liste ----

    [Fact]
    public void ListeBossaBosVeGecerliYokTur()
    {
        var model = MufredatYonetimiGorunumu.Liste([]);

        Assert.Empty(model.Satirlar);
        Assert.False(model.GecerliVar);
    }

    [Fact]
    public void ListeGecerliMufredatiBasaAlirSonraEniyiyi()
    {
        var model = MufredatYonetimiGorunumu.Liste(
        [
            Kayit(1, "Eski", false, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
            Kayit(2, "Geçerli ve eski", true, new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc)),
            Kayit(3, "Yeni", false, new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc)),
        ]);

        Assert.Equal(["Geçerli ve eski", "Yeni", "Eski"], model.Satirlar.Select(s => s.Ad));
        Assert.True(model.GecerliVar);
    }

    [Fact]
    public void ListeAyniZamandaKimligiBuyukOlanOnceGelir()
    {
        var zaman = new DateTime(2026, 5, 5, 10, 0, 0, DateTimeKind.Utc);

        var model = MufredatYonetimiGorunumu.Liste([Kayit(4, "A", false, zaman), Kayit(9, "B", false, zaman)]);

        Assert.Equal([9, 4], model.Satirlar.Select(s => s.Id));
    }

    [Fact]
    public void ListeSatiriSayilariVeGecerlilikAdiniTasir()
    {
        var satir = MufredatYonetimiGorunumu.Liste([Kayit(2, "X", true, DateTime.UtcNow, 240m)]).Satirlar.Single();

        Assert.Equal(12, satir.DersSayisi);
        Assert.Equal(2, satir.HavuzSayisi);
        Assert.Equal("Geçerli", satir.GecerlilikAdi);
        Assert.Equal("240", satir.ProgramAktsMetni);
    }

    [Fact]
    public void ListeGecerliOlmayanMufredatinAdiGecerliDegilDir()
    {
        var satir = MufredatYonetimiGorunumu.Liste([Kayit(1, "X", false, DateTime.UtcNow)]).Satirlar.Single();

        Assert.Equal("Geçerli değil", satir.GecerlilikAdi);
    }

    [Fact]
    public void ListeTarihiTurkiyeSaatiyleYazar()
    {
        // 19.12.2026 22:30 UTC = 20.12.2026 01:30 (UTC+3): gün sınırı Türkiye saatine göre.
        var satir = MufredatYonetimiGorunumu.Liste(
            [Kayit(1, "X", false, new DateTime(2026, 12, 19, 22, 30, 0, DateTimeKind.Utc))]).Satirlar.Single();

        Assert.Equal("20.12.2026", satir.OlusturulmaTarihi);
    }

    [Fact]
    public void ListeEfninUnspecifiedZamaniniUtcSayar()
    {
        var satir = MufredatYonetimiGorunumu.Liste(
            [Kayit(1, "X", false, new DateTime(2026, 12, 19, 22, 30, 0, DateTimeKind.Unspecified))]).Satirlar.Single();

        Assert.Equal("20.12.2026", satir.OlusturulmaTarihi);
    }

    // ---- Biçim ----

    [Theory]
    [InlineData(null, "—")]
    [InlineData("0", "0")]
    [InlineData("240", "240")]
    [InlineData("240.5", "240,5")]
    [InlineData("240.25", "240,25")]
    public void ProgramAktsEksikseCizgiYoksaTurkceBicimdeYazilir(string? deger, string beklenen)
    {
        decimal? akts = deger is null ? null : decimal.Parse(deger, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(beklenen, MufredatYonetimiBicimi.Akts(akts));
    }

    // ---- Yaz okulu ----

    [Fact]
    public void YazOkuluKaydiYoksaListeBostur()
    {
        Assert.Empty(MufredatYonetimiGorunumu.YazOkulu([], dersSayisi: 50));
    }

    [Fact]
    public void YazOkuluYilaGoreSayarKaydiOlmayaniBelirtilmediYapar()
    {
        var ozet = MufredatYonetimiGorunumu.YazOkulu(
        [
            new(2027, YazOkuluDurumu.Acilmiyor),
            new(2026, YazOkuluDurumu.Aciliyor),
            new(2026, YazOkuluDurumu.Aciliyor),
            new(2026, YazOkuluDurumu.Acilmiyor),
        ], dersSayisi: 10);

        Assert.Equal([(short)2026, (short)2027], ozet.Select(o => o.Yil));
        Assert.Equal(new YazOkuluYiliOzeti(2026, 2, 1, 7), ozet[0]);
        Assert.Equal(new YazOkuluYiliOzeti(2027, 0, 1, 9), ozet[1]);
    }

    [Fact]
    public void YazOkuluBelirtilmediEksiyeDusmez()
    {
        // Tutarsız veri (kayıt sayısı ders sayısından fazla) ekranı bozmaz.
        var ozet = MufredatYonetimiGorunumu.YazOkulu([new(2026, YazOkuluDurumu.Aciliyor), new(2026, YazOkuluDurumu.Aciliyor)], dersSayisi: 1);

        Assert.Equal(0, ozet.Single().Belirtilmedi);
    }

    // ---- Havuzlar ve ayrıntı ----

    private static MufredatVarligi OrnekMufredat()
    {
        var zorunlu = new Ders
        {
            Id = 1, Kod = "TST101", Ad = "Sentetik Zorunlu", Yariyil = 1, Kredi = 3, Akts = 5, OgretimDiliId = 1,
            Tur = DersTuru.Zorunlu, IcerikDurumu = IcerikDurumu.Mevcut,
        };
        var ingilizce = new Ders
        {
            Id = 2, Kod = "TST102", Ad = "Sentetik İngilizce", Yariyil = 1, Kredi = 2, Akts = 3, OgretimDiliId = 2,
            Tur = DersTuru.OrtakZorunlu, IcerikDurumu = IcerikDurumu.Alinmadi,
        };
        var secmeli = new Ders
        {
            Id = 3, Kod = "TST501", Ad = "Sentetik Seçmeli", Yariyil = null, Kredi = 3, Akts = 4, OgretimDiliId = 1,
            Tur = DersTuru.Secmeli, IcerikDurumu = IcerikDurumu.Yok,
        };

        var havuzB = new SecmeliHavuz { Id = 11, Kod = "B-SOS", Ad = "Sentetik sosyal havuz", HavuzTuruId = 2 };
        var havuzA = new SecmeliHavuz { Id = 10, Kod = "A-TEK", Ad = "Sentetik teknik havuz", HavuzTuruId = 1 };
        havuzA.HavuzDersleri.Add(new HavuzDersi { SecmeliHavuzId = 10, DersId = 3, Ders = secmeli });
        havuzA.SecimKurallari.Add(new HavuzSecimKurali { Id = 2, SecmeliHavuzId = 10, Yariyil = 6, SecimSayisi = 1, Sira = 1 });
        havuzA.SecimKurallari.Add(new HavuzSecimKurali
        {
            Id = 1, SecmeliHavuzId = 10, Yariyil = 1, SecimSayisi = 2, YuvaKredisi = 3, YuvaAkts = 4, Sira = 1,
        });

        return new MufredatVarligi
        {
            Id = 7, Ad = "Sentetik Müfredat", Gecerli = true, ProgramAkts = 240m,
            OlusturulmaZamani = new DateTime(2026, 12, 19, 22, 30, 0, DateTimeKind.Utc),
            Dersler = [zorunlu, ingilizce, secmeli],
            SecmeliHavuzlar = [havuzB, havuzA],
        };
    }

    [Fact]
    public void HavuzlarKodaGoreSiralanirKurallarYariyilaGore()
    {
        var havuzlar = MufredatYonetimiGorunumu.Havuzlar(OrnekMufredat(), HavuzTurleri);

        Assert.Equal(["A-TEK", "B-SOS"], havuzlar.Select(h => h.Kod));
        Assert.Equal(("Teknik", 1), (havuzlar[0].Tur, havuzlar[0].DersSayisi));
        Assert.Equal(["1. yarıyıl: 2 ders", "6. yarıyıl: 1 ders"], havuzlar[0].Kurallar.Select(k => k.Metin));
    }

    [Fact]
    public void KuralsizVeDerssizHavuzBosOzetVerir()
    {
        var havuz = MufredatYonetimiGorunumu.Havuzlar(OrnekMufredat(), HavuzTurleri)[1];

        Assert.Equal(0, havuz.DersSayisi);
        Assert.Empty(havuz.Kurallar);
        Assert.Equal("Sosyal", havuz.Tur);
    }

    [Fact]
    public void BilinmeyenHavuzTuruBosMetinOlur()
    {
        var mufredat = OrnekMufredat();
        mufredat.SecmeliHavuzlar.First().HavuzTuruId = 99;

        Assert.Contains(MufredatYonetimiGorunumu.Havuzlar(mufredat, HavuzTurleri), h => h.Tur == "");
    }

    [Fact]
    public void AyrintiTemelAlanlariTasir()
    {
        var model = MufredatYonetimiGorunumu.Ayrinti(OrnekMufredat(), Diller, HavuzTurleri, []);

        Assert.Equal((7, "Sentetik Müfredat", true), (model.Id, model.Ad, model.Gecerli));
        Assert.Equal(240m, model.ProgramAkts);
        Assert.Equal("240", model.ProgramAktsMetni);
        Assert.Equal("20.12.2026", model.OlusturulmaTarihi);
        Assert.Equal(3, model.DersSayisi);
        Assert.Equal(2, model.Havuzlar.Count);
        Assert.Empty(model.YazOkulu);
    }

    [Fact]
    public void AyrintiYariyilToplaminaSecmeliYuvayiKatar()
    {
        var plan = MufredatYonetimiGorunumu.Ayrinti(OrnekMufredat(), Diller, HavuzTurleri, []).Plan;

        var ilk = plan.Yariyillar.Single(y => y.Yariyil == 1);
        Assert.Equal(["TST101", "TST102"], ilk.Dersler.Select(d => d.Kod));
        // 3 + 2 kredi, 2 yuva × 3 kredi; 5 + 3 AKTS, 2 yuva × 4 AKTS. Havuzdaki seçmeli ders ayrıca toplanmaz.
        Assert.Equal(11m, ilk.Kredi);
        Assert.Equal(16m, ilk.Akts);
        Assert.DoesNotContain(plan.Yariyillar.SelectMany(y => y.Dersler), d => d.Kod == "TST501");
    }

    [Fact]
    public void AyrintiOgretimDiliniVeIcerikDurumunuGosterir()
    {
        var plan = MufredatYonetimiGorunumu.Ayrinti(OrnekMufredat(), Diller, HavuzTurleri, []).Plan;

        var ingilizce = plan.Yariyillar[0].Dersler.Single(d => d.Kod == "TST102");
        Assert.Equal("İngilizce", ingilizce.OgretimDili);
        Assert.Equal(IcerikDurumu.Alinmadi, ingilizce.IcerikDurumu);
        Assert.Equal(2, plan.IcerigiOlmayanDersSayisi);
    }

    [Fact]
    public void AyrintiYazOkuluOzetiniDersSayisiylaHesaplar()
    {
        var model = MufredatYonetimiGorunumu.Ayrinti(OrnekMufredat(), Diller, HavuzTurleri,
            [new(2026, YazOkuluDurumu.Aciliyor)]);

        Assert.Equal(new YazOkuluYiliOzeti(2026, 1, 0, 2), model.YazOkulu.Single());
    }

    [Fact]
    public void ProgramAktsGirilmemisseAyrintiCizgiGosterir()
    {
        var mufredat = OrnekMufredat();
        mufredat.ProgramAkts = null;

        var model = MufredatYonetimiGorunumu.Ayrinti(mufredat, Diller, HavuzTurleri, []);

        Assert.Null(model.ProgramAkts);
        Assert.Equal("—", model.ProgramAktsMetni);
    }

    [Fact]
    public void BosMufredatAyrintisiDersVeHavuzIcermez()
    {
        var bos = new MufredatVarligi { Id = 1, Ad = "Boş", OlusturulmaZamani = DateTime.UtcNow };

        var model = MufredatYonetimiGorunumu.Ayrinti(bos, Diller, HavuzTurleri, []);

        Assert.Equal("Geçerli değil", model.GecerlilikAdi);
        Assert.Empty(model.Plan.Yariyillar);
        Assert.Empty(model.Havuzlar);
        Assert.Equal(0, model.DersSayisi);
    }
}
