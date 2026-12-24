using Intibak.Web.Services.Hesap;

namespace Intibak.Tests.Yetkilendirme;

public sealed class OgrenciListesiCsvTestleri
{
    private const string Baslik = "OgrenciNo;AdSoyad;Eposta\n";
    private const string AlanAdi = "ogrenci.example";

    [Fact]
    public void BomTirnakVeEpostaBuyukHarfleriDesteklenir()
    {
        using var girdi = new StringReader("\uFEFF\"OgrenciNo\";AdSoyad;Eposta\n"
            + "001234567;\"Örnek; Öğrenci\";SENTETIK@OGRENCI.EXAMPLE");

        var sonuc = OgrenciListesiCsv.Oku(girdi, AlanAdi);

        Assert.Empty(sonuc.Hatalar);
        Assert.Equal(new OgrenciListeSatiri("001234567", "Örnek; Öğrenci", "sentetik@ogrenci.example"),
            Assert.Single(sonuc.Satirlar));
    }

    [Theory]
    [InlineData("", "boş")]
    [InlineData("123456789;Örnek;ornek@alt.ogrenci.example", "kurum alanına")]
    [InlineData("123456789;Örnek;ornek@ogrenci.example.invalid", "kurum alanına")]
    [InlineData("1234;Örnek;ornek@ogrenci.example", "öğrenci numarası")]
    [InlineData("123456789;Örnek", "üç sütun")]
    [InlineData("123456789;\"Örnek;ornek@ogrenci.example", "CSV biçimi")]
    public void HataliListeHicbirSatirDondurmez(string satir, string beklenen)
    {
        using var girdi = new StringReader(Baslik + satir);

        var sonuc = OgrenciListesiCsv.Oku(girdi, AlanAdi);

        Assert.Empty(sonuc.Satirlar);
        Assert.Contains(sonuc.Hatalar, hata => hata.Contains(beklenen, StringComparison.Ordinal));
        Assert.All(sonuc.Hatalar, hata => Assert.DoesNotContain("ornek@", hata));
    }

    [Fact]
    public void TekrarEdenNumaraVeAdresButunListeyiReddeder()
    {
        using var girdi = new StringReader(Baslik
            + "123456789;Örnek;ornek@ogrenci.example\n123456789;Örnek;ORNEK@ogrenci.example");

        var sonuc = OgrenciListesiCsv.Oku(girdi, AlanAdi);

        Assert.Empty(sonuc.Satirlar);
        Assert.Equal(2, sonuc.Hatalar.Count);
        Assert.All(sonuc.Hatalar, hata => Assert.StartsWith("Satır 3:", hata));
    }
}
