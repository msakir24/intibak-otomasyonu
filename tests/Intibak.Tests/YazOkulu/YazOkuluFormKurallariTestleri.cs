using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;
using static Intibak.Tests.YazOkulu.YazOkuluTestVerisi;

namespace Intibak.Tests.YazOkulu;

public class YazOkuluFormKurallariTestleri
{
    [Fact]
    public void BasvuruNumarasiMuafiyettenAyriBicimdedir()
    {
        Assert.Equal("Y-2027-00042", YazOkuluFormKurallari.BasvuruNo(2027, 42));
        Assert.Throws<ArgumentOutOfRangeException>(() => YazOkuluFormKurallari.BasvuruNo(2027, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => YazOkuluFormKurallari.BasvuruNo(2027, 100_000));
    }

    [Theory]
    [InlineData("231201001", (short)2023)]
    [InlineData("261201001", (short)2026)]
    [InlineData("991201001", (short)1999)]
    [InlineData("A31201001", null)]
    [InlineData("2", null)]
    [InlineData(null, null)]
    public void YerlesmeYiliNumaraninIlkIkiHanesindendir(string? no, short? beklenen) =>
        Assert.Equal(beklenen, YazOkuluFormKurallari.YerlestigiYil(no, 2026));

    [Theory]
    [InlineData(3, false, true)]
    [InlineData(4, false, false)]
    [InlineData(4, true, true)]
    [InlineData(5, true, false)]
    public void KartSiniriMezuniyetBeyaninaBaglidir(int kart, bool mezuniyet, bool eklenebilir) =>
        Assert.Equal(eklenebilir, YazOkuluFormKurallari.KartEklenebilirMi(kart, mezuniyet, Ayar));

    [Fact]
    public void GenelBilgiHatalari()
    {
        Assert.Empty(YazOkuluFormKurallari.GenelBilgiHatalari(Genel()));
        Assert.Single(YazOkuluFormKurallari.GenelBilgiHatalari(Genel() with { StajDurumu = null }));
        Assert.Single(YazOkuluFormKurallari.GenelBilgiHatalari(Genel() with { OncekiYazOkuluKredi = null })); // boş, sıfır sayılmaz
        Assert.Single(YazOkuluFormKurallari.GenelBilgiHatalari(Genel() with { OncekiYazOkuluAkts = -0.01m }));
        Assert.Single(YazOkuluFormKurallari.GenelBilgiHatalari(Genel() with { SuYazOkuluKredi = 1.005m }));
        Assert.Empty(YazOkuluFormKurallari.GenelBilgiHatalari(Genel() with { SuYazOkuluAkts = 999.99m }));
        Assert.Single(YazOkuluFormKurallari.GenelBilgiHatalari(Genel() with { SuYazOkuluAkts = 1000m }));
        Assert.Single(YazOkuluFormKurallari.GenelBilgiHatalari(Genel() with
        {
            StajDurumu = StajDurumu.Var, StajBaslangic = new(2027, 7, 2), StajBitis = new(2027, 7, 1),
        }));
    }

    [Fact]
    public void KartHatalari()
    {
        Assert.Empty(YazOkuluFormKurallari.KartHatalari(Girdi()));
        Assert.Empty(YazOkuluFormKurallari.KartHatalari(Girdi() with { KarsiAkts = null })); // AKTS isteğe bağlı
        Assert.Empty(YazOkuluFormKurallari.KartHatalari(Girdi() with { OsymProgramPuaniId = 5, KarsiUniversite = null, KarsiProgram = null }));
        Assert.Equal(2, YazOkuluFormKurallari.KartHatalari(Girdi() with { KarsiUniversite = " ", KarsiProgram = null }).Count);
        Assert.Single(YazOkuluFormKurallari.KartHatalari(Girdi() with { YerelKredi = null }));
        Assert.Single(YazOkuluFormKurallari.KartHatalari(Girdi() with { KarsiOgretimDiliId = null }));
        Assert.Single(YazOkuluFormKurallari.KartHatalari(Girdi() with { YazOkuluBitis = null }));
        Assert.Single(YazOkuluFormKurallari.KartHatalari(Girdi() with { YazOkuluBitis = new(2027, 6, 30) }));
        Assert.Empty(YazOkuluFormKurallari.KartHatalari(Girdi() with { YazOkuluBitis = new(2027, 7, 1) }));
        Assert.Single(YazOkuluFormKurallari.KartHatalari(Girdi() with { KarsiDersKodu = new string('A', 21) }));
        Assert.Single(YazOkuluFormKurallari.KartHatalari(Girdi() with { KarsiDersAdi = "Ders\u0007" }));
        Assert.Single(YazOkuluFormKurallari.KartHatalari(Girdi() with { DersDurumu = 0 }));
    }

    [Theory]
    [InlineData(YazOkuluDersDurumu.NotYukseltme, HarfNotu.FF, false)]
    [InlineData(YazOkuluDersDurumu.NotYukseltme, HarfNotu.F, false)]
    [InlineData(YazOkuluDersDurumu.NotYukseltme, HarfNotu.BB, true)] // kayıt engellenmez; ön kontrol uyuşmazlık verir
    [InlineData(YazOkuluDersDurumu.NotYukseltme, null, true)]
    [InlineData(YazOkuluDersDurumu.BasarisizDers, HarfNotu.FF, true)]
    [InlineData(YazOkuluDersDurumu.BasarisizDers, HarfNotu.DC, true)]
    [InlineData(YazOkuluDersDurumu.BasarisizDers, HarfNotu.CC, false)]
    [InlineData(YazOkuluDersDurumu.BasarisizDers, HarfNotu.AA, false)]
    [InlineData(YazOkuluDersDurumu.DahaOnceAlinmamis, null, true)]
    [InlineData(YazOkuluDersDurumu.DahaOnceAlinmamis, HarfNotu.CC, false)]
    public void DersDurumuMevcutNotlaTutarliOlmali(YazOkuluDersDurumu durum, HarfNotu? not, bool gecerli) =>
        Assert.Equal(gecerli, YazOkuluFormKurallari.DurumNotHatasi(durum, not) is null);

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("https://ornek.example.test/takvim", true)]
    [InlineData("http://ornek.example.test", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("file:///c:/x", false)]
    [InlineData("/goreli/yol", false)]
    [InlineData("https://kullanici:parola@ornek.example.test", false)]
    public void BaglantiYalnizcaHttpVeHttpsOlabilir(string? baglanti, bool gecerli) =>
        Assert.Equal(gecerli, YazOkuluFormKurallari.BaglantiGecerliMi(baglanti));

    [Fact]
    public void GonderimEksikleriSayilir()
    {
        Assert.Empty(Eksikler(Taslak(Kart())));
        Assert.Single(YazOkuluFormKurallari.GonderimEksikleri(Taslak(Kart()), profilVar: true, donemAcik: false, Ayar));
        Assert.Single(YazOkuluFormKurallari.GonderimEksikleri(Taslak(Kart()), profilVar: false, donemAcik: true, Ayar));
        Assert.Single(Eksikler(Taslak()));

        var transkriptsiz = Taslak(Kart());
        transkriptsiz.Belgeler.Single().Tur = BelgeTuru.DersIcerigi;
        Assert.Contains("transkript", Assert.Single(Eksikler(transkriptsiz)));

        var yilsiz = Taslak(Kart());
        yilsiz.YerlestigiYil = null;
        Assert.Single(Eksikler(yilsiz));

        var gecmeyen = Taslak(Kart());
        gecmeyen.Belgeler.Single().KontrolDurumu = BelgeKontrolDurumu.Gecmedi;
        Assert.Single(Eksikler(gecmeyen));
    }

    [Fact]
    public void MezuniyetBeyaniKalkincaFazlaKartGonderimiEngeller()
    {
        var b = Taslak(Enumerable.Range(1, 5).Select(i => Kart(i, kredi: 1m, akts: 1m)).ToArray());
        b.MezuniyetBeyani = true;
        Assert.Empty(Eksikler(b));
        b.MezuniyetBeyani = false;
        Assert.Contains("1 dersi çıkarın", Assert.Single(Eksikler(b)));
        Assert.Equal(5, b.Kartlar.Count);
    }

    [Fact]
    public void OnKontrolUyusmazligiGonderimiEngellemez()
    {
        var b = Taslak(Kart(kredi: 1m));
        Assert.Contains(YazOkuluOnKontrolleri.Hesapla(b, new Dictionary<int, YazOkuluDurumu>(), Ayar).KartinKontrolleri(1), k => k.Sonuc == KontrolSonucu.Uyusmazlik);
        Assert.Empty(Eksikler(b));
    }

    [Fact]
    public void KartDersVeProgramBilgisiniKayittanAlir()
    {
        var ders = new Ders { Id = 101, Kod = "SNT101", Ad = "Sentetik Ders", Kredi = 3m, Akts = 5m, OgretimDiliId = 2, Yariyil = 4 };
        var program = new OsymProgramPuani { Id = 5, ProgramKodu = "S1", UniversiteAdi = "Listedeki Üniversite", ProgramAdi = "Listedeki Program", EnKucukPuan = 300m };
        var kart = Kart();
        YazOkuluBasvuruServisi.KartiDoldur(kart, Girdi() with { OsymProgramPuaniId = 5, KarsiDersAdi = " Karşı Ders ", TakvimBaglantisi = " " }, ders, program);
        Assert.Equal(("SNT101", 3m, 5m, 2, (byte?)4), (kart.DersKodu, kart.DersKredisi, kart.DersAktsi, kart.DersOgretimDiliId, kart.DersYariyili));
        Assert.Equal(("Listedeki Üniversite", "Listedeki Program", false, (int?)5), (kart.KarsiUniversite, kart.KarsiProgram, kart.OgrenciBeyani, kart.OsymProgramPuaniId));
        Assert.Equal("Karşı Ders", kart.KarsiDersAdi);
        Assert.Null(kart.TakvimBaglantisi);

        // Elle girişe dönülünce listedeki programın puanı kartta kalmaz.
        kart.KarsiTabanPuani = 300m;
        YazOkuluBasvuruServisi.KartiDoldur(kart, Girdi(), ders, null);
        Assert.True(kart.OgrenciBeyani);
        Assert.Null(kart.KarsiTabanPuani);
        Assert.Null(kart.OsymProgramPuaniId);
        Assert.Equal("Sentetik Üniversitesi", kart.KarsiUniversite);
    }

    [Fact]
    public void OgrenciFormundaGanoVePuanAlaniYoktur()
    {
        var alanlar = typeof(GenelBilgiGirdisi).GetProperties().Concat(typeof(KartGirdisi).GetProperties()).Select(p => p.Name).ToList();
        Assert.DoesNotContain(alanlar, a => a.Contains("Gano", StringComparison.OrdinalIgnoreCase) || a.Contains("TabanPuan", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BelgeYuklemeKurallari()
    {
        Assert.Null(YazOkuluBelgeServisi.YuklemeHatasi(YazOkuluBasvuruDurumu.Taslak, BelgeTuru.Transkript, 29));
        Assert.NotNull(YazOkuluBelgeServisi.YuklemeHatasi(YazOkuluBasvuruDurumu.Taslak, BelgeTuru.Transkript, 30));
        Assert.NotNull(YazOkuluBelgeServisi.YuklemeHatasi(YazOkuluBasvuruDurumu.Gonderildi, BelgeTuru.Transkript, 0));
        Assert.All(Enum.GetValues<BelgeTuru>().Except([BelgeTuru.Transkript, BelgeTuru.DersIcerigi]),
            t => Assert.NotNull(YazOkuluBelgeServisi.YuklemeHatasi(YazOkuluBasvuruDurumu.Taslak, t, 0)));
    }

    private static IReadOnlyList<string> Eksikler(YazOkuluBasvurusu b) => YazOkuluFormKurallari.GonderimEksikleri(b, profilVar: true, donemAcik: true, Ayar);
}
