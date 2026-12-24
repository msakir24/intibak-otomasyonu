using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Tests.MufredatAktarimi;

// Sentetik veri: kodlar ve adlar gerçek bir müfredata ait değildir.
public class AktarimModeliTestleri
{
    [Fact]
    public void HucreDegeri_BoslukluMetinBosSayilir()
    {
        Assert.True(HucreDegeri.Bos.BosMu);
        Assert.True(HucreDegeri.MetinOlarak("   ").BosMu);
        Assert.False(HucreDegeri.MetinOlarak(" TST101 ").BosMu);
        Assert.False(HucreDegeri.SayiOlarak(0).BosMu);
        Assert.False(HucreDegeri.HataOlarak("#N/A").BosMu);
    }

    [Fact]
    public void HucreDegeri_GecersizGirdileriReddeder()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HucreDegeri.SayiOlarak(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => HucreDegeri.SayiOlarak(double.PositiveInfinity));
        Assert.Throws<ArgumentException>(() => HucreDegeri.HataOlarak(" "));
    }

    [Fact]
    public void HucreDegeri_TuruVeDegeriTasir()
    {
        var sayi = HucreDegeri.SayiOlarak(3.5);
        var hata = HucreDegeri.HataOlarak("#DIV/0!");

        Assert.Equal(HucreTuru.Sayi, sayi.Tur);
        Assert.Equal(3.5, sayi.Sayi);
        Assert.Null(sayi.Metin);
        Assert.Equal(HucreTuru.Hata, hata.Tur);
        Assert.Equal("#DIV/0!", hata.Metin);
    }

    [Fact]
    public void Satir_KisaSatirdaEksikHucreBosDoner()
    {
        var satir = new AktarimSatiri(5, [HucreDegeri.MetinOlarak("TST101")]);

        Assert.Equal("TST101", satir.Hucre(0).Metin);
        Assert.Same(HucreDegeri.Bos, satir.Hucre(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => satir.Hucre(-1));
    }

    [Fact]
    public void Satir_YalnizcaBosHucrelerdenOlusuyorsaBostur()
    {
        Assert.True(new AktarimSatiri(2, []).BosMu);
        Assert.True(new AktarimSatiri(2, [HucreDegeri.Bos, HucreDegeri.MetinOlarak("  ")]).BosMu);
        Assert.False(new AktarimSatiri(2, [HucreDegeri.Bos, HucreDegeri.SayiOlarak(1)]).BosMu);
    }

    [Fact]
    public void Satir_ExcelSatirNumarasiniKorur()
    {
        Assert.Equal(17, new AktarimSatiri(17, []).ExcelSatirNo);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AktarimSatiri(0, []));
    }

    [Fact]
    public void Sayfa_AlanlariTasirVeBaslikSatiriVarsayilanOlarakBirdir()
    {
        var sayfa = new AktarimSayfasi("Dersler", ["Ders kodu", "Ders adı"], [new AktarimSatiri(2, [])]);

        Assert.Equal("Dersler", sayfa.Ad);
        Assert.Equal(2, sayfa.Basliklar.Count);
        Assert.Single(sayfa.Satirlar);
        Assert.Equal(1, sayfa.BaslikSatirNo);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AktarimSayfasi("Dersler", [], [], baslikSatirNo: 0));
    }

    [Fact]
    public void Bildirimler_UyariAktarimiEngellemez()
    {
        var bildirimler = new AktarimBildirimleri();
        bildirimler.UyariEkle("Dersler", null, "Not", "Tanınmayan sütun yok sayıldı.");

        Assert.False(bildirimler.HataVarMi);
        Assert.Single(bildirimler.Uyarilar);
        Assert.Empty(bildirimler.Hatalar);
    }

    [Fact]
    public void Bildirimler_HatalariSayfaSatirVeSutunlaToplar()
    {
        var bildirimler = new AktarimBildirimleri();
        bildirimler.HataEkle("Dersler", 14, "Kredi", "En fazla 2 ondalık basamak olabilir.");
        bildirimler.HataEkle("Müfredat", null, null, "Müfredat adı boş olamaz.");
        bildirimler.UyariEkle("Dersler", null, "Not", "Tanınmayan sütun yok sayıldı.");

        Assert.True(bildirimler.HataVarMi);
        Assert.Equal(2, bildirimler.Hatalar.Count());
        Assert.Equal(3, bildirimler.Tumu.Count);

        var ilk = bildirimler.Tumu[0];
        Assert.Equal(BildirimDuzeyi.Hata, ilk.Duzey);
        Assert.Equal("Dersler", ilk.Sayfa);
        Assert.Equal(14, ilk.Satir);
        Assert.Equal("Kredi", ilk.Sutun);
    }

    [Fact]
    public void Bildirimler_BosMesajKabulEtmez()
    {
        var bildirimler = new AktarimBildirimleri();
        Assert.Throws<ArgumentException>(() => bildirimler.HataEkle("Dersler", 2, null, " "));
    }
}
