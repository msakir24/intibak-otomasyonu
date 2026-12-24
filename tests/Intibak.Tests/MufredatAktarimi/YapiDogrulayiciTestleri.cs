using Intibak.Web.Services.MufredatAktarimi;
using static Intibak.Tests.MufredatAktarimi.SentetikTablo;
using S = Intibak.Web.Services.MufredatAktarimi.MufredatSablonu;

namespace Intibak.Tests.MufredatAktarimi;

// Sentetik veri; gerçek müfredat değildir.
public class YapiDogrulayiciTestleri
{
    private static (AktarimYapisi? Yapi, AktarimBildirimleri Bildirimler) Dogrula(AktarimDosyasi dosya)
    {
        var bildirimler = new AktarimBildirimleri();
        return (YapiDogrulayici.Dogrula(dosya, bildirimler), bildirimler);
    }

    // ---- Geçerli yapı ----

    [Fact]
    public void GecerliDosya_BildirimsizYapiUretir()
    {
        var (yapi, bildirimler) = Dogrula(Dosya(GecerliSayfalar()));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Tumu);
        Assert.Equal(2, yapi.Dersler.VeriSatirlari.Count);
        Assert.Equal("TST101", yapi.Dersler.Hucre(yapi.Dersler.VeriSatirlari[0], S.DersKodu).Metin);
        Assert.True(yapi.MufredatAlanlari.ContainsKey(S.MufredatAdiAlani));
        Assert.Equal(3, yapi.MufredatAlanlari[S.YazOkuluYiliAlani].ExcelSatirNo);
    }

    [Fact]
    public void SayfaAdlari_KirpilmisVeTurkceKurallarlaBuyukKucukHarfeDuyarsiz()
    {
        var sayfalar = GecerliSayfalar();
        sayfalar[0] = Yeniden(sayfalar[0], "  MÜFREDAT ");
        sayfalar[1] = Yeniden(sayfalar[1], "DERSLER");
        sayfalar[2] = Yeniden(sayfalar[2], "seçmeli havuzlar");
        sayfalar[3] = Yeniden(sayfalar[3], "SEÇİM KURALLARI");

        var (yapi, bildirimler) = Dogrula(Dosya(sayfalar));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Tumu);
        Assert.Equal(S.Dersler.Ad, yapi.Dersler.Ad); // bildirimlerde şablondaki ad kullanılır
    }

    [Fact]
    public void SayfaAdi_NoktasizIIleYazilmissaEslesmez()
    {
        var sayfalar = GecerliSayfalar();
        sayfalar[3] = Yeniden(sayfalar[3], "SECIM KURALLARI"); // ç ve İ yerine c ve I

        var (yapi, bildirimler) = Dogrula(Dosya(sayfalar));

        Assert.Null(yapi);
        Assert.Contains(bildirimler.Hatalar, h => h.Sayfa == S.SecimKurallari.Ad && h.Mesaj.Contains("bulunamadı"));
        Assert.Contains(bildirimler.Uyarilar, u => u.Sayfa == "SECIM KURALLARI");
    }

    // ---- Sayfalar ----

    [Fact]
    public void EksikSayfalarinHepsiRaporlanir()
    {
        var sayfalar = GecerliSayfalar().Where(s => s.Ad != S.Dersler.Ad && s.Ad != S.HavuzDersleri.Ad);

        var (yapi, bildirimler) = Dogrula(Dosya(sayfalar));

        Assert.Null(yapi);
        Assert.Equal([S.Dersler.Ad, S.HavuzDersleri.Ad], bildirimler.Hatalar.Select(h => h.Sayfa).Order());
        Assert.All(bildirimler.Hatalar, h => Assert.Null(h.Satir));
    }

    [Fact]
    public void AyniAdaUyanIkiSayfaHatadir()
    {
        var sayfalar = GecerliSayfalar();
        sayfalar.Add(Yeniden(sayfalar[1], "DERSLER "));

        var (yapi, bildirimler) = Dogrula(Dosya(sayfalar));

        Assert.Null(yapi);
        var hata = Assert.Single(bildirimler.Hatalar);
        Assert.Contains("birden fazla sayfa", hata.Mesaj);
    }

    [Fact]
    public void AciklamaSayfasiSessizce_DigerSayfalarUyariylaYokSayilir()
    {
        var sayfalar = GecerliSayfalar();
        sayfalar.Add(Sayfa("Açıklama", ["Not"], ["Bu sayfa okunmaz."]));
        sayfalar.Add(Sayfa("Notlar", ["Not"], ["Başka bir sayfa."]));

        var (yapi, bildirimler) = Dogrula(Dosya(sayfalar));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Hatalar);
        var uyari = Assert.Single(bildirimler.Uyarilar);
        Assert.Equal("Notlar", uyari.Sayfa);
    }

    // ---- Sütunlar ----

    [Fact]
    public void SutunlarKonumaDegilAdaGoreBulunur()
    {
        var dersler = Sayfa(S.Dersler.Ad,
            [" ders türü ", "AKTS", "ders ADI", "Kredi", "DERS KODU", "Öğretim Dili", "YARIYIL"],
            ["Zorunlu", 5, "Sentetik Ders", 3, "TST101", "Türkçe", 1]);

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.Dersler.Ad, dersler));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Hatalar);
        var satir = Assert.Single(yapi.Dersler.VeriSatirlari);
        Assert.Equal("TST101", yapi.Dersler.Hucre(satir, S.DersKodu).Metin);
        Assert.Equal(3, yapi.Dersler.Hucre(satir, S.Kredi).Sayi);
        Assert.Equal("Zorunlu", yapi.Dersler.Hucre(satir, S.DersTuru).Metin);
    }

    [Fact]
    public void EksikIstegeBagliSutunBosSayilir()
    {
        var dersler = Sayfa(S.Dersler.Ad,
            [S.DersKodu, S.DersAdi, S.Yariyil, S.Kredi, S.Akts, S.OgretimDili, S.DersTuru],
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu"]);

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.Dersler.Ad, dersler));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Tumu);
        var satir = yapi.Dersler.VeriSatirlari[0];
        Assert.False(yapi.Dersler.SutunVar(S.YazOkulu));
        Assert.Same(HucreDegeri.Bos, yapi.Dersler.Hucre(satir, S.YazOkulu));
        Assert.Same(HucreDegeri.Bos, yapi.Dersler.Hucre(satir, S.Sira));
    }

    [Fact]
    public void EksikZorunluSutunlarinHepsiBaslikSatiriylaRaporlanir()
    {
        var kurallar = Sayfa(S.SecimKurallari.Ad, [S.HavuzKodu, S.YuvaKredisi], ["HVZ-T", 3]);

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.SecimKurallari.Ad, kurallar));

        Assert.Null(yapi);
        Assert.Equal([S.SecimSayisi, S.Yariyil], bildirimler.Hatalar.Select(h => h.Sutun).Order());
        Assert.All(bildirimler.Hatalar, h =>
        {
            Assert.Equal(S.SecimKurallari.Ad, h.Sayfa);
            Assert.Equal(1, h.Satir);
        });
    }

    [Fact]
    public void YariyilSutunuSecmeliIcinBosOlabilseDeBulunmalidir()
    {
        var dersler = Sayfa(S.Dersler.Ad,
            [S.DersKodu, S.DersAdi, S.Kredi, S.Akts, S.OgretimDili, S.DersTuru],
            ["TST301", "Sentetik Seçmeli", 2, 4, "Türkçe", "Seçmeli"]);

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.Dersler.Ad, dersler));

        Assert.Null(yapi);
        Assert.Equal(S.Yariyil, Assert.Single(bildirimler.Hatalar).Sutun);
    }

    [Fact]
    public void TaninmayanSutunUyaridirAktarimiEngellemez()
    {
        var havuzlar = Sayfa(S.SecmeliHavuzlar.Ad,
            [S.HavuzKodu, S.HavuzAdi, S.HavuzTuru, "Açıklama notu"],
            ["HVZ-T", "Sentetik Havuz", "Teknik", "yok sayılır"]);

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.SecmeliHavuzlar.Ad, havuzlar));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Hatalar);
        var uyari = Assert.Single(bildirimler.Uyarilar);
        Assert.Equal("Açıklama notu", uyari.Sutun);
        Assert.Equal(1, uyari.Satir);
    }

    [Theory]
    [InlineData("Kredi", " kredi ")]
    [InlineData("Not", "NOT")] // tanınmayan başlık da olsa tekrar belirsizdir
    public void TekrarlananBaslikHatadir(string ilk, string ikinci)
    {
        var dersler = Sayfa(S.Dersler.Ad, [.. Basliklar(S.Dersler), ilk, ikinci], []);

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.Dersler.Ad, dersler));

        Assert.Null(yapi);
        var hata = Assert.Single(bildirimler.Hatalar);
        Assert.Contains("kez geçiyor", hata.Mesaj);
        Assert.Equal(1, hata.Satir);
    }

    [Fact]
    public void BasligiBosSutundakiVeriUyariVerir_VeriYoksaSessiz()
    {
        var veriyle = Sayfa(S.HavuzDersleri.Ad, [S.HavuzKodu, "", S.DersKodu], ["HVZ-T", "kayıp veri", "TST301"]);
        var verisiz = Sayfa(S.HavuzDersleri.Ad, [S.HavuzKodu, "  ", S.DersKodu], ["HVZ-T", null, "TST301"]);

        var (yapi1, bildirimler1) = Dogrula(GecerliDosyaIle(S.HavuzDersleri.Ad, veriyle));
        var (yapi2, bildirimler2) = Dogrula(GecerliDosyaIle(S.HavuzDersleri.Ad, verisiz));

        Assert.NotNull(yapi1);
        var uyari = Assert.Single(bildirimler1.Uyarilar);
        Assert.Equal("2. sütun", uyari.Sutun);
        Assert.NotNull(yapi2);
        Assert.Empty(bildirimler2.Tumu);
    }

    // ---- Boş satırlar ----

    [Fact]
    public void BosSatirlarAtlanirExcelSatirNumarasiKorunur()
    {
        var havuzDersleri = Sayfa(S.HavuzDersleri.Ad, [S.HavuzKodu, S.DersKodu, "Not"],
            ["HVZ-T", "TST301", null], // satır 2
            null,                       // satır 3: tamamen boş
            ["  ", "", null],           // satır 4: yalnızca boşluk
            [null, null, "yalnızca tanınmayan sütunda"], // satır 5: tanınan sütunlar boş
            ["HVZ-T", "TST302", null]); // satır 6

        var (yapi, _) = Dogrula(GecerliDosyaIle(S.HavuzDersleri.Ad, havuzDersleri));

        Assert.NotNull(yapi);
        Assert.Equal([2, 6], yapi.HavuzDersleri.VeriSatirlari.Select(s => s.ExcelSatirNo));
    }

    [Fact]
    public void ExcelHataHucresiOlanSatirBosSayilmaz()
    {
        var havuzDersleri = Sayfa(S.HavuzDersleri.Ad, [S.HavuzKodu, S.DersKodu], [null, HucreDegeri.HataOlarak("#N/A")]);

        var (yapi, _) = Dogrula(GecerliDosyaIle(S.HavuzDersleri.Ad, havuzDersleri));

        Assert.NotNull(yapi);
        Assert.Single(yapi.HavuzDersleri.VeriSatirlari); // değer hatası satır doğrulamasında (B2.4) raporlanır
    }

    // ---- Müfredat sayfası (Alan / Değer) ----

    [Fact]
    public void Mufredat_BasliklarAlanVeDegerOlmali()
    {
        var sayfa = Sayfa(S.MufredatSayfasi, ["Alan", "Deger"], [S.MufredatAdiAlani, "TEST"]); // "Değer" yerine "Deger"

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.MufredatSayfasi, sayfa));

        Assert.Null(yapi);
        Assert.Contains(bildirimler.Hatalar, h => h.Sutun == S.DegerBasligi && h.Mesaj.Contains("bulunamadı"));
        Assert.Contains(bildirimler.Uyarilar, u => u.Sutun == "Deger");
    }

    [Fact]
    public void Mufredat_BasliklarBuyukKucukHarfeDuyarsiz()
    {
        var sayfa = Sayfa(S.MufredatSayfasi, [" ALAN ", "değer"], ["müfredat ADI", "TEST"]);

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.MufredatSayfasi, sayfa));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Tumu);
        Assert.Equal("TEST", yapi.MufredatAlanlari[S.MufredatAdiAlani].Deger.Metin);
    }

    [Fact]
    public void Mufredat_TekrarEdenAlanHatadirIlkSatirSoylenir()
    {
        var sayfa = MufredatSayfasi((S.MufredatAdiAlani, "A"), (S.YazOkuluYiliAlani, 2026), ("MÜFREDAT ADI", "B"));

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.MufredatSayfasi, sayfa));

        Assert.Null(yapi);
        var hata = Assert.Single(bildirimler.Hatalar);
        Assert.Equal(4, hata.Satir);
        Assert.Contains("ilki satır 2", hata.Mesaj);
    }

    [Fact]
    public void Mufredat_TaninmayanVeAdiBosAlanUyariylaYokSayilir()
    {
        var sayfa = MufredatSayfasi((S.MufredatAdiAlani, "TEST"), ("Bölüm", "Sentetik"), ("", "sahipsiz değer"));

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.MufredatSayfasi, sayfa));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Hatalar);
        Assert.Equal([3, 4], bildirimler.Uyarilar.Select(u => u.Satir!.Value));
        Assert.Single(yapi.MufredatAlanlari);
    }

    [Fact]
    public void Mufredat_AdiAlaniYoksaHatadir()
    {
        var sayfa = MufredatSayfasi((S.YazOkuluYiliAlani, 2026));

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.MufredatSayfasi, sayfa));

        Assert.Null(yapi);
        Assert.Contains("'Müfredat adı' alanı bulunamadı", Assert.Single(bildirimler.Hatalar).Mesaj);
    }

    [Fact]
    public void Mufredat_AdiDegeriBossaYapiGecerDegerB24teDenetlenir()
    {
        var sayfa = MufredatSayfasi((S.MufredatAdiAlani, "   "));

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.MufredatSayfasi, sayfa));

        Assert.NotNull(yapi);
        Assert.Empty(bildirimler.Hatalar);
        Assert.True(yapi.MufredatAlanlari[S.MufredatAdiAlani].Deger.BosMu);
    }

    [Fact]
    public void Mufredat_AlanHucresindeExcelHatasiHatadir()
    {
        var sayfa = MufredatSayfasi((S.MufredatAdiAlani, "TEST"));
        sayfa = new AktarimSayfasi(sayfa.Ad, sayfa.Basliklar,
            [.. sayfa.Satirlar, new AktarimSatiri(3, [HucreDegeri.HataOlarak("#REF!"), HucreDegeri.MetinOlarak("x")])]);

        var (yapi, bildirimler) = Dogrula(GecerliDosyaIle(S.MufredatSayfasi, sayfa));

        Assert.Null(yapi);
        Assert.Contains("#REF!", Assert.Single(bildirimler.Hatalar).Mesaj);
    }

    // ---- Sonuç ----

    [Fact]
    public void BirdenCokYapiHatasiBirlikteRaporlanir()
    {
        var sayfalar = GecerliSayfalar().Where(s => s.Ad != S.HavuzDersleri.Ad).ToList();
        sayfalar[0] = MufredatSayfasi((S.YazOkuluYiliAlani, 2026));
        sayfalar[1] = Sayfa(S.Dersler.Ad, [S.DersKodu, S.DersAdi], []);

        var (yapi, bildirimler) = Dogrula(Dosya(sayfalar));

        Assert.Null(yapi);
        Assert.Contains(bildirimler.Hatalar, h => h.Sayfa == S.HavuzDersleri.Ad);
        Assert.Contains(bildirimler.Hatalar, h => h.Sayfa == S.MufredatSayfasi);
        Assert.Equal(5, bildirimler.Hatalar.Count(h => h.Sayfa == S.Dersler.Ad)); // 5 zorunlu sütun eksik
    }

    [Fact]
    public void OncedenVarOlanBildirimlerSonucuEtkilemez()
    {
        var bildirimler = new AktarimBildirimleri();
        bildirimler.HataEkle("Başka", null, null, "Önceki bir hata.");

        var yapi = YapiDogrulayici.Dogrula(Dosya(GecerliSayfalar()), bildirimler);

        Assert.NotNull(yapi);
        Assert.Single(bildirimler.Hatalar);
    }

    private static AktarimSayfasi Yeniden(AktarimSayfasi sayfa, string ad) =>
        new(ad, sayfa.Basliklar, sayfa.Satirlar, sayfa.BaslikSatirNo);
}
