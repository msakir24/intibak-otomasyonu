using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;
using static Intibak.Tests.YazOkulu.YazOkuluTestVerisi;

namespace Intibak.Tests.YazOkulu;

/// <summary>Ön kontrollerin sınır değerleri (Yönerge Md. 18; SÜ Yaz Okulu Yönergesi Md. 9, 10, 12). Veriler sentetiktir.</summary>
public class YazOkuluOnKontrolTestleri
{
    private static readonly IReadOnlyDictionary<int, YazOkuluDurumu> DurumYok = new Dictionary<int, YazOkuluDurumu>();

    // ---- Kredi, dil ----

    [Theory]
    [InlineData("3", KontrolSonucu.Uygun)]
    [InlineData("3.01", KontrolSonucu.Uygun)]
    [InlineData("2.99", KontrolSonucu.Uyusmazlik)]
    [InlineData(null, KontrolSonucu.KontrolEdilemedi)]
    public void YerelKrediEsitVeyaYuksekOlmali(string? yerel, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.Kredi(Sayi(yerel), 3m).Sonuc);

    [Theory]
    [InlineData(1, 1, KontrolSonucu.Uygun)]
    [InlineData(1, 2, KontrolSonucu.Uygun)]
    [InlineData(2, 2, KontrolSonucu.Uygun)]
    [InlineData(2, 1, KontrolSonucu.Uyusmazlik)]
    [InlineData(2, null, KontrolSonucu.KontrolEdilemedi)]
    public void YalnizcaIngilizceDersteDilKosuluVar(int dersDili, int? karsiDil, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.OgretimDili(dersDili, karsiDil).Sonuc);

    // ---- Taban puan (kabul testi 8) ----

    [Theory]
    [InlineData("300.00000", "300.00000", KontrolSonucu.Uyusmazlik)]
    [InlineData("300.00000", "300.00001", KontrolSonucu.Uygun)]
    [InlineData("300.00000", "299.99999", KontrolSonucu.Uyusmazlik)]
    [InlineData(null, "300", KontrolSonucu.KontrolEdilemedi)]
    [InlineData("300", null, KontrolSonucu.KontrolEdilemedi)]
    [InlineData(null, null, KontrolSonucu.KontrolEdilemedi)]
    public void TabanPuanKesinOlarakYuksekOlmali(string? kendi, string? karsi, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.TabanPuan(Sayi(kendi), Sayi(karsi), false).Sonuc);

    [Fact]
    public void ElleGirilenProgramdaTabanPuanKarsilastirilmaz()
    {
        var b = Taslak(Kart());
        b.KendiTabanPuani = 300m;
        Assert.Equal(KontrolSonucu.KontrolEdilemedi, KartSonucu(b, KontrolKodu.TabanPuan).Sonuc);
    }

    [Theory]
    [InlineData(GirisTuru.Yks, 2023, false)]
    [InlineData(GirisTuru.DikeyGecis, 2023, false)]
    [InlineData(GirisTuru.Yks, 2024, true)]
    [InlineData(GirisTuru.KurumlarArasiYatayGecis, 2023, true)]
    [InlineData(GirisTuru.KurumIciYatayGecis, 2023, true)]
    [InlineData(GirisTuru.MerkeziYerlestirme, 2023, true)]
    [InlineData(GirisTuru.Af, 2023, true)]
    public void GecisleGelendeVeYilFarkindaEsasBolumceDogrulanmali(GirisTuru giris, short profilYili, bool beklenen)
    {
        var b = Taslak(Kart());
        b.GirisTuru = giris;
        b.ProfilGirisYili = profilYili;
        Assert.Equal(beklenen, KartSonucu(b, KontrolKodu.TabanPuan).EsasBolumceDogrulanmali);
    }

    [Fact]
    public void EnSonYilPuaniKullanildiysaAciklamadaYazar()
    {
        var kart = Kart();
        kart.OgrenciBeyani = false;
        kart.KarsiTabanPuani = 310m;
        kart.KarsiPuanKaynakYili = 2026;
        kart.KarsiPuanKaynagi = TabanPuanKaynagi.EnSonYil;
        var b = Taslak(kart);
        b.KendiTabanPuani = 300m;
        var sonuc = KartSonucu(b, KontrolKodu.TabanPuan);
        Assert.Equal(KontrolSonucu.Uygun, sonuc.Sonuc);
        Assert.Contains("2023 puanı olmadığı için 2026 puanı kullanıldı", sonuc.Aciklama);
    }

    // ---- Bölümde açılma, not yükseltme, staj ----

    [Theory]
    [InlineData(YazOkuluDurumu.Aciliyor, KontrolSonucu.Uyusmazlik)]
    [InlineData(YazOkuluDurumu.Acilmiyor, KontrolSonucu.Uygun)]
    [InlineData(null, KontrolSonucu.KontrolEdilemedi)]
    public void BolumdeAcilanDersUyusmazliktir(YazOkuluDurumu? durum, KontrolSonucu beklenen)
    {
        var sonuc = YazOkuluOnKontrolleri.BolumdeAcilma(durum);
        Assert.Equal(beklenen, sonuc.Sonuc);
        // Sistem üniversitenin diğer birimlerini bilmez; uygun sonuç bu hatırlatma olmadan verilmez.
        Assert.Equal(durum == YazOkuluDurumu.Acilmiyor, sonuc.Not is not null);
    }

    [Theory]
    [InlineData(HarfNotu.AA, KontrolSonucu.Uyusmazlik)]
    [InlineData(HarfNotu.BA, KontrolSonucu.Uyusmazlik)]
    [InlineData(HarfNotu.BB, KontrolSonucu.Uyusmazlik)]
    [InlineData(HarfNotu.CB, KontrolSonucu.Uygun)]
    [InlineData(HarfNotu.CC, KontrolSonucu.Uygun)]
    [InlineData(HarfNotu.DC, KontrolSonucu.KontrolEdilemedi)]
    [InlineData(HarfNotu.FF, KontrolSonucu.KontrolEdilemedi)]
    [InlineData(HarfNotu.F, KontrolSonucu.KontrolEdilemedi)]
    [InlineData(HarfNotu.NotsuzBasarili, KontrolSonucu.KontrolEdilemedi)]
    [InlineData(null, KontrolSonucu.KontrolEdilemedi)]
    public void NotYukseltmedeMevcutNotBbdenDusukOlmali(HarfNotu? not, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.NotYukseltme(YazOkuluDersDurumu.NotYukseltme, not, Ayar).Sonuc);

    [Fact]
    public void NotYukseltmeDegilseMevcutNotAranmaz() =>
        Assert.Equal(KontrolSonucu.Uygun, YazOkuluOnKontrolleri.NotYukseltme(YazOkuluDersDurumu.BasarisizDers, HarfNotu.FF, Ayar).Sonuc);

    [Theory]
    [InlineData("2027-06-01", "2027-06-30", KontrolSonucu.Uygun)] // bir gün önce biter
    [InlineData("2027-06-01", "2027-07-01", KontrolSonucu.Uyusmazlik)] // başladığı gün biter
    [InlineData("2027-07-10", "2027-07-20", KontrolSonucu.Uyusmazlik)] // içinde
    [InlineData("2027-06-01", "2027-09-30", KontrolSonucu.Uyusmazlik)] // kapsar
    [InlineData("2027-08-15", "2027-09-10", KontrolSonucu.Uyusmazlik)] // bittiği gün başlar
    [InlineData("2027-08-16", "2027-09-10", KontrolSonucu.Uygun)] // bir gün sonra başlar
    public void StajCakismasindaAraliklarKapalidir(string baslangic, string bitis, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.Staj(StajDurumu.Var, DateOnly.Parse(baslangic), DateOnly.Parse(bitis),
            new(2027, 7, 1), new(2027, 8, 15)).Sonuc);

    [Fact]
    public void StajTarihiEksikseKontrolEdilemez()
    {
        Assert.Equal(KontrolSonucu.KontrolEdilemedi, YazOkuluOnKontrolleri.Staj(StajDurumu.Var, null, new(2027, 7, 1), new(2027, 7, 1), new(2027, 8, 1)).Sonuc);
        Assert.Equal(KontrolSonucu.KontrolEdilemedi, YazOkuluOnKontrolleri.Staj(null, null, null, new(2027, 7, 1), new(2027, 8, 1)).Sonuc);
        Assert.Equal(KontrolSonucu.Uygun, YazOkuluOnKontrolleri.Staj(StajDurumu.Yok, null, null, new(2027, 7, 1), new(2027, 8, 1)).Sonuc);
    }

    // ---- Veri olmayan koşullar ----

    [Fact]
    public void VerisiOlmayanKosullarGizlenmezKontrolEdilemediVerir()
    {
        var kontroller = YazOkuluOnKontrolleri.Hesapla(Taslak(Kart()), DurumYok, Ayar).KartinKontrolleri(1);
        foreach (var kod in new[] { KontrolKodu.BaharKaydi, KontrolKodu.OnKosul, KontrolKodu.YillikVeyaBitirme, KontrolKodu.UstYariyil })
            Assert.Equal(KontrolSonucu.KontrolEdilemedi, Assert.Single(kontroller, k => k.Kod == kod).Sonuc);
    }

    [Theory]
    [InlineData(true, KontrolSonucu.Uygun, KontrolSonucu.Uygun, KontrolSonucu.Uyusmazlik)]
    [InlineData(false, KontrolSonucu.Uyusmazlik, KontrolSonucu.Uyusmazlik, KontrolSonucu.Uygun)]
    public void VeriGelinceKosullarSonucVerir(bool deger, KontrolSonucu bahar, KontrolSonucu onKosul, KontrolSonucu yillik)
    {
        Assert.Equal(bahar, YazOkuluOnKontrolleri.BaharKaydi(deger).Sonuc);
        Assert.Equal(onKosul, YazOkuluOnKontrolleri.OnKosul(deger).Sonuc);
        Assert.Equal(yillik, YazOkuluOnKontrolleri.YillikVeyaBitirme(deger).Sonuc);
    }

    // ---- Üst yarıyıl (R-Y Md. 9/4) ----

    [Theory]
    [InlineData(4, 1, true, "2.00", KontrolSonucu.Uygun)] // kendi sınıfı: koşul aranmaz
    [InlineData(5, 1, true, "3.00", KontrolSonucu.Uygun)]
    [InlineData(5, 1, true, "2.99", KontrolSonucu.Uyusmazlik)]
    [InlineData(5, 1, true, "2.9999", KontrolSonucu.Uyusmazlik)]
    [InlineData(5, 1, true, null, KontrolSonucu.KontrolEdilemedi)]
    [InlineData(5, 1, null, "3.50", KontrolSonucu.KontrolEdilemedi)]
    [InlineData(5, 1, false, "3.50", KontrolSonucu.Uyusmazlik)]
    [InlineData(5, 2, true, "3.50", KontrolSonucu.Uygun)]
    [InlineData(5, 3, true, "3.50", KontrolSonucu.Uyusmazlik)]
    [InlineData(7, 1, true, "4.00", KontrolSonucu.Uyusmazlik)] // iki üst sınıf
    public void IkinciSiniftaUstYariyilKosullari(int yariyil, int sira, bool? altSiniflar, string? gano, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.UstYariyil((byte)yariyil, sira, new(2, altSiniflar, true), Sayi(gano), Ayar).Sonuc);

    [Fact]
    public void HazirliktaUstYariyilOlmazSinifVeyaYariyilYoksaKontrolEdilemez()
    {
        Assert.Equal(KontrolSonucu.Uyusmazlik, YazOkuluOnKontrolleri.UstYariyil(1, 1, new(0, true, true), 4m, Ayar).Sonuc);
        Assert.Equal(KontrolSonucu.KontrolEdilemedi, YazOkuluOnKontrolleri.UstYariyil(null, 0, new(2, true, true), 4m, Ayar).Sonuc);
        Assert.Equal(KontrolSonucu.KontrolEdilemedi, YazOkuluOnKontrolleri.UstYariyil(5, 0, AkademikDurum.Bilinmiyor, 4m, Ayar).Sonuc);
    }

    [Fact]
    public void UstYariyildanGuzVeBaharDersleriAyriSayilir()
    {
        var kartlar = Enumerable.Range(1, 5).Select(i => Kart(i)).ToArray();
        byte[] yariyillar = [5, 6, 5, 6, 5]; // üçüncü güz dersi sınırı aşar
        for (var i = 0; i < kartlar.Length; i++) kartlar[i].DersYariyili = yariyillar[i];
        var b = Taslak(kartlar);
        b.Gano = 3.2m;

        var sonuc = YazOkuluOnKontrolleri.Hesapla(b, DurumYok, Ayar, new AkademikDurum(2, true, true));
        Assert.Equal([KontrolSonucu.Uygun, KontrolSonucu.Uygun, KontrolSonucu.Uygun, KontrolSonucu.Uygun, KontrolSonucu.Uyusmazlik],
            sonuc.Kartlar.Select(k => k.Kontroller.Single(x => x.Kod == KontrolKodu.UstYariyil).Sonuc));
    }

    // ---- Dönemlik yük ----

    [Theory]
    [InlineData("16", "24", false, KontrolSonucu.Uygun)]
    [InlineData("16.01", "24", false, KontrolSonucu.Uyusmazlik)]
    [InlineData("16", "24.01", false, KontrolSonucu.Uyusmazlik)]
    [InlineData("20", "30", true, KontrolSonucu.Uygun)]
    [InlineData("20.01", "30", true, KontrolSonucu.Uyusmazlik)]
    [InlineData("20", "30.01", true, KontrolSonucu.Uyusmazlik)]
    [InlineData("16", null, false, KontrolSonucu.KontrolEdilemedi)]
    [InlineData("16.01", null, false, KontrolSonucu.Uyusmazlik)] // eksik AKTS kesin aşımı gizlemez
    public void DonemlikYukSinirDegerleri(string kredi, string? akts, bool mezuniyet, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.DonemlikYuk([(Sayi(kredi), Sayi(akts))], 0, 0, mezuniyet, Ayar).Sonuc);

    [Theory]
    [InlineData(4, false, KontrolSonucu.Uygun)]
    [InlineData(5, false, KontrolSonucu.Uyusmazlik)]
    [InlineData(5, true, KontrolSonucu.Uygun)]
    [InlineData(6, true, KontrolSonucu.Uyusmazlik)]
    public void DonemlikDersSayisiSiniri(int ders, bool mezuniyet, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.DonemlikYuk(Enumerable.Repeat(((decimal?)1m, (decimal?)1m), ders).ToList(), 0, 0, mezuniyet, Ayar).Sonuc);

    [Fact]
    public void SelcuktanAlinanDerslerDonemlikYukeEklenirBirikimeEklenmez()
    {
        var b = Taslak(Kart(kredi: 10m, akts: 15m));
        b.SuYazOkuluKredi = 6.01m;
        b.SuYazOkuluAkts = 0;
        var genel = YazOkuluOnKontrolleri.Hesapla(b, DurumYok, Ayar).Genel;
        Assert.Equal(KontrolSonucu.Uyusmazlik, genel.Single(k => k.Kod == KontrolKodu.DonemlikYuk).Sonuc);
        Assert.Equal(KontrolSonucu.Uygun, genel.Single(k => k.Kod == KontrolKodu.BirikimliYuk).Sonuc);

        b.SuYazOkuluKredi = null;
        Assert.NotNull(YazOkuluOnKontrolleri.Hesapla(b, DurumYok, Ayar).Genel.Single(k => k.Kod == KontrolKodu.DonemlikYuk).Not);
    }

    // ---- Birikimli yük ----

    [Theory]
    [InlineData(BirikimliSinirYorumu.BiriAsilirsa, "6", "14", KontrolSonucu.Uygun)] // 16 kredi, 24 AKTS: tam sınır
    [InlineData(BirikimliSinirYorumu.BiriAsilirsa, "6.01", "14", KontrolSonucu.Uyusmazlik)]
    [InlineData(BirikimliSinirYorumu.BiriAsilirsa, "6", "14.01", KontrolSonucu.Uyusmazlik)]
    [InlineData(BirikimliSinirYorumu.IkisiBirdenAsilirsa, "6.01", "14", KontrolSonucu.Uygun)]
    [InlineData(BirikimliSinirYorumu.IkisiBirdenAsilirsa, "6.01", "14.01", KontrolSonucu.Uyusmazlik)]
    [InlineData(BirikimliSinirYorumu.YalnizcaKredi, "6", "14.01", KontrolSonucu.Uygun)]
    [InlineData(BirikimliSinirYorumu.YalnizcaKredi, "6.01", "14", KontrolSonucu.Uyusmazlik)]
    [InlineData(BirikimliSinirYorumu.YalnizcaAkts, "6.01", "14", KontrolSonucu.Uygun)]
    [InlineData(BirikimliSinirYorumu.YalnizcaAkts, "6", "14.01", KontrolSonucu.Uyusmazlik)]
    public void BirikimliSinirOncekiBeyanVeBuBasvuruylaHesaplanir(BirikimliSinirYorumu yorum, string oncekiKredi, string oncekiAkts, KontrolSonucu beklenen) =>
        Assert.Equal(beklenen, YazOkuluOnKontrolleri.BirikimliYuk([(10m, 10m)], Sayi(oncekiKredi), Sayi(oncekiAkts), Ayar with { BirikimliYorum = yorum }).Sonuc);

    [Fact]
    public void MezuniyetBeyaniBirikimliSiniriDegistirmez()
    {
        var b = Taslak(Kart(kredi: 17m, akts: 20m));
        b.MezuniyetBeyani = true;
        var genel = YazOkuluOnKontrolleri.Hesapla(b, DurumYok, Ayar).Genel;
        Assert.Equal(KontrolSonucu.Uygun, genel.Single(k => k.Kod == KontrolKodu.DonemlikYuk).Sonuc);
        Assert.Equal(KontrolSonucu.Uyusmazlik, genel.Single(k => k.Kod == KontrolKodu.BirikimliYuk).Sonuc);
    }

    [Fact]
    public void BirikimliSinirdaEksikAktsKontrolEdilemediVerir() =>
        Assert.Equal(KontrolSonucu.KontrolEdilemedi, YazOkuluOnKontrolleri.BirikimliYuk([(3m, null)], 0, 0, Ayar).Sonuc);

    // ---- Bütün başvuru ----

    [Fact]
    public void HerKarttaOnKontrolVeBasvurudaIkiYukKontroluVardirDurumDegismez()
    {
        var b = Taslak(Kart(1), Kart(2));
        var sonuc = YazOkuluOnKontrolleri.Hesapla(b, new Dictionary<int, YazOkuluDurumu> { [101] = YazOkuluDurumu.Aciliyor }, Ayar);
        Assert.All(sonuc.Kartlar, k => Assert.Equal(Enum.GetValues<KontrolKodu>()[..10], k.Kontroller.Select(x => x.Kod)));
        Assert.Equal([KontrolKodu.DonemlikYuk, KontrolKodu.BirikimliYuk], sonuc.Genel.Select(k => k.Kod));
        Assert.Equal(KontrolSonucu.Uyusmazlik, sonuc.KartinKontrolleri(1).Single(k => k.Kod == KontrolKodu.BolumdeAcilma).Sonuc);
        Assert.Equal(KontrolSonucu.KontrolEdilemedi, sonuc.KartinKontrolleri(2).Single(k => k.Kod == KontrolKodu.BolumdeAcilma).Sonuc);
        Assert.Equal(YazOkuluBasvuruDurumu.Taslak, b.Durum);
    }

    [Fact]
    public void OzetteUygunlarTekSatirdaSorunlarVeNotlarAyridir()
    {
        var ozet = YazOkuluOnKontrolleri.Ozetle(
        [
            YazOkuluOnKontrolleri.Kredi(3m, 3m),
            YazOkuluOnKontrolleri.OgretimDili(1, 1),
            YazOkuluOnKontrolleri.BolumdeAcilma(YazOkuluDurumu.Acilmiyor),
            YazOkuluOnKontrolleri.TabanPuan(300m, 301m, esasDogrulanmali: true),
            YazOkuluOnKontrolleri.BaharKaydi(null),
        ]);
        Assert.Equal("Uygun görünüyor: Kredi, Öğretim dili, Bölümde açılma.", ozet.UygunOzeti);
        Assert.Equal([KontrolKodu.TabanPuan, KontrolKodu.BaharKaydi], ozet.Sorunlar.Select(k => k.Kod));
        Assert.Single(ozet.Notlar);
        Assert.Null(YazOkuluOnKontrolleri.Ozetle([YazOkuluOnKontrolleri.BaharKaydi(null)]).UygunOzeti);
    }

    private static OnKontrol KartSonucu(YazOkuluBasvurusu b, KontrolKodu kod) =>
        YazOkuluOnKontrolleri.Hesapla(b, DurumYok, Ayar).KartinKontrolleri(1).Single(k => k.Kod == kod);

    private static decimal? Sayi(string? metin) =>
        metin is null ? null : decimal.Parse(metin, System.Globalization.CultureInfo.InvariantCulture);
}
