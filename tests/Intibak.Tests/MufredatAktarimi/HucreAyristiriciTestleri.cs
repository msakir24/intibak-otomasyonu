using System.Globalization;
using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Tests.MufredatAktarimi;

// Sentetik değerler; gerçek bir müfredata ait değildir.
public class HucreAyristiriciTestleri
{
    private static readonly HucreKonumu Konum = new("Dersler", 7, "Kredi");

    private static HucreDegeri M(string metin) => HucreDegeri.MetinOlarak(metin);
    private static HucreDegeri S(double sayi) => HucreDegeri.SayiOlarak(sayi);

    private static (bool Basarili, decimal? Deger, AktarimBildirimleri Bildirimler) KrediAkts(HucreDegeri hucre, bool zorunlu = true)
    {
        var bildirimler = new AktarimBildirimleri();
        var basarili = HucreAyristirici.KrediAkts(hucre, Konum, bildirimler, zorunlu, out var deger);
        return (basarili, deger, bildirimler);
    }

    private static (bool Basarili, int? Deger, AktarimBildirimleri Bildirimler) TamSayi(
        HucreDegeri hucre, bool zorunlu = true, int enAz = 1, int enCok = 255)
    {
        var bildirimler = new AktarimBildirimleri();
        var basarili = HucreAyristirici.TamSayi(hucre, Konum, bildirimler, zorunlu, enAz, enCok, out var deger);
        return (basarili, deger, bildirimler);
    }

    private static (bool Basarili, string? Deger, AktarimBildirimleri Bildirimler) Metin(
        HucreDegeri hucre, bool zorunlu = true, int enCokUzunluk = 16)
    {
        var bildirimler = new AktarimBildirimleri();
        var basarili = HucreAyristirici.Metin(hucre, Konum, bildirimler, zorunlu, enCokUzunluk, out var deger);
        return (basarili, deger, bildirimler);
    }

    private static void TekHataOlmali(AktarimBildirimleri bildirimler, string mesajParcasi)
    {
        var hata = Assert.Single(bildirimler.Tumu);
        Assert.Equal(BildirimDuzeyi.Hata, hata.Duzey);
        Assert.Equal("Dersler", hata.Sayfa);
        Assert.Equal(7, hata.Satir);
        Assert.Equal("Kredi", hata.Sutun);
        Assert.Contains(mesajParcasi, hata.Mesaj);
    }

    // ---- Kredi / AKTS: metin hücresi ----

    [Theory]
    [InlineData("3", "3")]
    [InlineData("0", "0")]
    [InlineData("3,5", "3.5")]
    [InlineData("3.5", "3.5")]
    [InlineData("3,50", "3.50")]
    [InlineData("7.25", "7.25")]
    [InlineData("999,99", "999.99")]
    [InlineData("  4,5  ", "4.5")] // baş/son boşluk kırpılır
    [InlineData("-0", "0")]
    public void KrediAkts_GecerliMetinler(string girdi, string beklenen)
    {
        var (basarili, deger, bildirimler) = KrediAkts(M(girdi));

        Assert.True(basarili);
        Assert.Equal(decimal.Parse(beklenen, CultureInfo.InvariantCulture), deger);
        Assert.Empty(bildirimler.Tumu);
    }

    [Theory]
    [InlineData("1.234,5")] // binlik ayracı
    [InlineData("1,234.5")]
    [InlineData("1 000")] // sayı içinde boşluk
    [InlineData("3 5")]
    [InlineData("1e2")] // bilimsel gösterim
    [InlineData("1E-2")]
    [InlineData("+3")]
    [InlineData(",5")]
    [InlineData("5,")]
    [InlineData("3,5,0")]
    [InlineData("üç")]
    [InlineData("٣")] // ASCII dışı rakam
    public void KrediAkts_GecersizBicimReddedilir(string girdi)
    {
        var (basarili, deger, bildirimler) = KrediAkts(M(girdi));

        Assert.False(basarili);
        Assert.Null(deger);
        TekHataOlmali(bildirimler, "geçerli bir sayı değil");
    }

    [Theory]
    [InlineData("3,456")]
    [InlineData("0.001")]
    [InlineData("3,500")] // değer 3,5 olsa da 3 basamak yazılmış; yuvarlanmaz
    [InlineData("1.000")] // Türkçede "bin" olarak okunabilir; tahmin edilmez, reddedilir
    public void KrediAkts_UcOndalikBasamakYuvarlanmazReddedilir(string girdi)
    {
        var (basarili, _, bildirimler) = KrediAkts(M(girdi));

        Assert.False(basarili);
        TekHataOlmali(bildirimler, "En fazla 2 ondalık basamak");
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("-0,5")]
    public void KrediAkts_NegatifDegerSifirdanKucukOlamaz(string girdi)
    {
        var (basarili, _, bildirimler) = KrediAkts(M(girdi));

        Assert.False(basarili);
        TekHataOlmali(bildirimler, "Sıfırdan küçük olamaz");
    }

    [Fact]
    public void KrediAkts_UstSinirAsimi()
    {
        var (basarili, _, bildirimler) = KrediAkts(M("1000"));

        Assert.False(basarili);
        TekHataOlmali(bildirimler, "En fazla 999,99");
    }

    [Fact]
    public void KrediAkts_HemSinirAsimiHemFazlaBasamakTekHataVerir()
    {
        // 999,991 iki kuralı da ihlal eder; kullanıcıya aynı hücre için yalnızca ilk sorun (basamak sayısı) bildirilir.
        var (basarili, _, bildirimler) = KrediAkts(M("999,991"));

        Assert.False(basarili);
        TekHataOlmali(bildirimler, "En fazla 2 ondalık basamak");
    }

    // ---- Kredi / AKTS: Excel sayısal hücresi ----

    [Theory]
    [InlineData(3d, "3")]
    [InlineData(3.5, "3.5")]
    [InlineData(999.99, "999.99")]
    [InlineData(0.1 + 0.2, "0.3")] // 0.30000000000000004: kayan nokta kalıntısı, gerçek basamak değil
    [InlineData(1.1 * 3, "3.3")] // 3.3000000000000003
    [InlineData(4.35 * 100 / 100, "4.35")]
    public void KrediAkts_SayisalHucreKalintilariGecerliDegeriReddettirmez(double girdi, string beklenen)
    {
        var (basarili, deger, bildirimler) = KrediAkts(S(girdi));

        Assert.True(basarili);
        Assert.Equal(decimal.Parse(beklenen, CultureInfo.InvariantCulture), deger);
        Assert.Empty(bildirimler.Tumu);
    }

    [Theory]
    [InlineData(3.456)]
    [InlineData(2.675)] // ikili gösterimi 2,67499…; yine de kullanıcının girdiği 3. basamak korunur ve reddedilir
    [InlineData(0.001)]
    [InlineData(999.991)]
    public void KrediAkts_SayisalHucredeGercekUcuncuBasamakReddedilir(double girdi)
    {
        var (basarili, _, bildirimler) = KrediAkts(S(girdi));

        Assert.False(basarili);
        TekHataOlmali(bildirimler, "En fazla 2 ondalık basamak");
    }

    [Theory]
    [InlineData(-1d, "Sıfırdan küçük olamaz")]
    [InlineData(1000d, "En fazla 999,99")]
    [InlineData(1e300, "geçerli aralıkta değil")]
    public void KrediAkts_SayisalHucreAralikDisi(double girdi, string mesaj)
    {
        var (basarili, _, bildirimler) = KrediAkts(S(girdi));

        Assert.False(basarili);
        TekHataOlmali(bildirimler, mesaj);
    }

    // ---- Boş ve Excel hata hücresi (bütün ayrıştırıcılar için ortak) ----

    [Fact]
    public void BosHucre_ZorunluysaHata_DegilseGecerliVeNull()
    {
        var zorunlu = KrediAkts(HucreDegeri.Bos, zorunlu: true);
        Assert.False(zorunlu.Basarili);
        TekHataOlmali(zorunlu.Bildirimler, "boş bırakılamaz");

        var istegeBagli = KrediAkts(M("   "), zorunlu: false);
        Assert.True(istegeBagli.Basarili);
        Assert.Null(istegeBagli.Deger);
        Assert.Empty(istegeBagli.Bildirimler.Tumu);
    }

    [Theory]
    [InlineData("#N/A")]
    [InlineData("#DIV/0!")]
    [InlineData("#VALUE!")]
    public void ExcelHataHucresi_IsteğeBagliAlandaBileHatadir(string kod)
    {
        var hucre = HucreDegeri.HataOlarak(kod);

        var kredi = KrediAkts(hucre, zorunlu: false);
        var tamSayi = TamSayi(hucre, zorunlu: false);
        var metin = Metin(hucre, zorunlu: false);

        Assert.False(kredi.Basarili);
        Assert.False(tamSayi.Basarili);
        Assert.False(metin.Basarili);
        TekHataOlmali(kredi.Bildirimler, kod);
        TekHataOlmali(tamSayi.Bildirimler, "Excel hata değeri");
        TekHataOlmali(metin.Bildirimler, "Excel hata değeri");
    }

    // ---- Tam sayı ----

    [Theory]
    [InlineData("1", 1)]
    [InlineData(" 8 ", 8)]
    [InlineData("08", 8)]
    [InlineData("255", 255)]
    public void TamSayi_GecerliMetinler(string girdi, int beklenen)
    {
        var (basarili, deger, bildirimler) = TamSayi(M(girdi));

        Assert.True(basarili);
        Assert.Equal(beklenen, deger);
        Assert.Empty(bildirimler.Tumu);
    }

    [Theory]
    [InlineData("5,5")]
    [InlineData("5.0")] // ondalık ayraçlı yazım tam sayıya çevrilmez
    [InlineData("1e1")]
    [InlineData("+3")]
    [InlineData("3 0")]
    [InlineData("beş")]
    public void TamSayi_GecersizMetinlerReddedilir(string girdi)
    {
        var (basarili, deger, bildirimler) = TamSayi(M(girdi));

        Assert.False(basarili);
        Assert.Null(deger);
        TekHataOlmali(bildirimler, "bir tam sayı değil");
    }

    [Theory]
    [InlineData(5d, 5)]
    [InlineData(4.999999999999999, 5)] // formül kalıntısı: 15 anlamlı basamakta 5
    [InlineData(1d, 1)]
    public void TamSayi_SayisalHucre(double girdi, int beklenen)
    {
        var (basarili, deger, _) = TamSayi(S(girdi));

        Assert.True(basarili);
        Assert.Equal(beklenen, deger);
    }

    [Fact]
    public void TamSayi_SayisalHucredeKesirSessizceKesilmez()
    {
        var (basarili, deger, bildirimler) = TamSayi(S(5.5));

        Assert.False(basarili);
        Assert.Null(deger);
        TekHataOlmali(bildirimler, "Tam sayı olmalıdır; 5,5");
    }

    [Theory]
    [InlineData("0", "En az 1")]
    [InlineData("-3", "En az 1")]
    [InlineData("256", "En fazla 255")]
    public void TamSayi_AralikSinirlari(string girdi, string mesaj)
    {
        var (basarili, _, bildirimler) = TamSayi(M(girdi));

        Assert.False(basarili);
        TekHataOlmali(bildirimler, mesaj);
    }

    [Fact]
    public void TamSayi_CokBuyukDegerIstisnaFirlatmaz()
    {
        var metin = TamSayi(M("99999999999999999999999999999999"), enCok: int.MaxValue);
        var sayi = TamSayi(S(1e300), enCok: int.MaxValue);

        Assert.False(metin.Basarili);
        Assert.False(sayi.Basarili);
        Assert.Single(metin.Bildirimler.Hatalar);
        Assert.Single(sayi.Bildirimler.Hatalar);
    }

    // ---- Metin ----

    [Theory]
    [InlineData("  BİL 101  ", "BİL 101")] // aradaki boşluk korunur
    [InlineData("TST101", "TST101")]
    public void Metin_YalnizcaBastakiVeSondakiBoslukKirpilir(string girdi, string beklenen)
    {
        var (basarili, deger, _) = Metin(M(girdi));

        Assert.True(basarili);
        Assert.Equal(beklenen, deger);
    }

    [Fact]
    public void Metin_UzunlukSiniriKirpilmisMetneGoreOlculur()
    {
        Assert.True(Metin(M("  " + new string('A', 16) + "  ")).Basarili);

        var (basarili, _, bildirimler) = Metin(M(new string('A', 17)));
        Assert.False(basarili);
        TekHataOlmali(bildirimler, "En fazla 16 karakter");
    }

    [Fact]
    public void Metin_TamSayiOlanSayisalHucreMetneCevrilir()
    {
        var (basarili, deger, _) = Metin(S(3301101));

        Assert.True(basarili);
        Assert.Equal("3301101", deger);
    }

    [Fact]
    public void Metin_KesirliSayisalHucreHatadir()
    {
        var (basarili, _, bildirimler) = Metin(S(3.5));

        Assert.False(basarili);
        TekHataOlmali(bildirimler, "metin girilmelidir");
    }

    // ---- Liste değeri ----

    [Theory]
    [InlineData("Zorunlu", DersTuru.Zorunlu)]
    [InlineData("ORTAK ZORUNLU", DersTuru.OrtakZorunlu)]
    [InlineData("  seçmeli ", DersTuru.Secmeli)]
    [InlineData("SEÇMELİ", DersTuru.Secmeli)]
    public void ListeDegeri_DersTuruTurkceKurallarlaEslesir(string girdi, DersTuru beklenen)
    {
        var bildirimler = new AktarimBildirimleri();
        var basarili = HucreAyristirici.ListeDegeri(M(girdi), Konum, bildirimler, true, ListeSecenekleri.DersTurleri, out var deger);

        Assert.True(basarili);
        Assert.Equal(beklenen, deger);
    }

    [Theory]
    [InlineData("Seçmeli havuz")] // eş anlamlı dönüştürülmez
    [InlineData("Secmeli")] // aksan farkı
    [InlineData("SECMELI")]
    [InlineData("Zorunlu ders")]
    public void ListeDegeri_TanimsizYazimReddedilirVeGecerliDegerlerSoylenir(string girdi)
    {
        var bildirimler = new AktarimBildirimleri();
        var basarili = HucreAyristirici.ListeDegeri(M(girdi), Konum, bildirimler, true, ListeSecenekleri.DersTurleri, out _);

        Assert.False(basarili);
        TekHataOlmali(bildirimler, "Geçerli değerler: Zorunlu, Ortak zorunlu, Seçmeli");
    }

    [Fact]
    public void ListeDegeri_BosYazOkuluBelirtilmediAnlaminaGelir()
    {
        var bildirimler = new AktarimBildirimleri();
        var basarili = HucreAyristirici.ListeDegeri(HucreDegeri.Bos, Konum, bildirimler, false, ListeSecenekleri.YazOkuluDurumlari, out var deger);

        Assert.True(basarili);
        Assert.Null(deger);
        Assert.Empty(bildirimler.Tumu);
    }

    [Theory]
    [InlineData("açılıyor", YazOkuluDurumu.Aciliyor)]
    [InlineData("AÇILMIYOR", YazOkuluDurumu.Acilmiyor)]
    public void ListeDegeri_YazOkuluDurumu(string girdi, YazOkuluDurumu beklenen)
    {
        var bildirimler = new AktarimBildirimleri();
        HucreAyristirici.ListeDegeri(M(girdi), Konum, bildirimler, false, ListeSecenekleri.YazOkuluDurumlari, out var deger);

        Assert.Equal(beklenen, deger);
    }

    [Fact]
    public void ListeDegeri_VeritabanindanGelenListeyleCalisir()
    {
        // Öğretim dili listesi B2.4'te veritabanından gelecek; burada aynı biçimde sentetik liste verilir.
        IReadOnlyList<ListeSecenegi<int>> diller = [new("Türkçe", 1), new("İngilizce", 2)];
        var bildirimler = new AktarimBildirimleri();

        Assert.True(HucreAyristirici.ListeDegeri(M("ingilizce"), Konum, bildirimler, true, diller, out var dil));
        Assert.Equal(2, dil);
        Assert.False(HucreAyristirici.ListeDegeri(M("INGILIZCE"), Konum, bildirimler, true, diller, out _));
        Assert.False(HucreAyristirici.ListeDegeri(M("Almanca"), Konum, bildirimler, true, diller, out _));
        Assert.Equal(2, bildirimler.Hatalar.Count());
    }

    // ---- Kültür bağımsızlığı ----

    [Theory]
    [InlineData("en-US")]
    [InlineData("tr-TR")]
    [InlineData("de-DE")]
    public void SayiAyristirmaMakineKulturundenBagimsiz(string kultur)
    {
        var onceki = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(kultur);

            Assert.Equal(3.5m, KrediAkts(M("3,5")).Deger);
            Assert.Equal(3.5m, KrediAkts(M("3.5")).Deger);
            Assert.False(KrediAkts(M("1.234,5")).Basarili);
            Assert.Equal(12, TamSayi(M("12")).Deger);
        }
        finally
        {
            CultureInfo.CurrentCulture = onceki;
        }
    }

    [Fact]
    public void BirdenCokHataAyniBildirimListesindeToplanir()
    {
        var bildirimler = new AktarimBildirimleri();

        HucreAyristirici.KrediAkts(M("-1"), new("Dersler", 2, "Kredi"), bildirimler, true, out _);
        HucreAyristirici.KrediAkts(M("3,456"), new("Dersler", 3, "AKTS"), bildirimler, true, out _);
        HucreAyristirici.TamSayi(M("0"), new("Dersler", 4, "Yarıyıl"), bildirimler, true, 1, 255, out _);

        Assert.Equal([2, 3, 4], bildirimler.Hatalar.Select(h => h.Satir!.Value));
    }
}
