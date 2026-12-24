using Intibak.Web.Services;

namespace Intibak.Tests.Panel;

// Gelen yazı / üst yazı girdi denetimlerinin sınır testleri; veritabanı gerekmez.
public class YazismaKurallariTestleri
{
    private static readonly DateOnly Bugun = new(2026, 12, 22);
    private static readonly TimeOnly Saat = new(14, 0);

    [Theory]
    [InlineData("E.123", 0, 1, true)]     // bugün
    [InlineData("E.123", -1, 1, true)]
    [InlineData("E.123", 1, 1, false)]    // yarın
    [InlineData("E.123", 0, 0, false)]    // seçim yok
    [InlineData("", 0, 1, false)]
    [InlineData(null, 0, 1, false)]
    [InlineData("E.\t1", 0, 1, false)]    // denetim karakteri
    [InlineData("E.\n1", 0, 1, false)]
    public void GelenYaziGirdisi(string? sayi, int gunFarki, int secim, bool gecerli)
    {
        var sonuc = YazismaKurallari.GelenHatasi(sayi, Bugun.AddDays(gunFarki), Bugun, secim);

        Assert.Equal(gecerli ? null : "Yazı sayısını, geçerli bir tarihi ve en az bir başvuruyu girin.", sonuc);
    }

    [Fact]
    public void GelenYaziSayisi_SinirVeBosTarih()
    {
        Assert.Null(YazismaKurallari.GelenHatasi(new string('A', 80), Bugun, Bugun, 1));
        Assert.NotNull(YazismaKurallari.GelenHatasi(new string('A', 81), Bugun, Bugun, 1));
        Assert.NotNull(YazismaKurallari.GelenHatasi("E.1", default, Bugun, 1));
    }

    [Theory]
    [InlineData(0, 0, true)]     // yazı ve toplantı bugün
    [InlineData(0, -1, true)]
    [InlineData(-1, 0, false)]   // toplantı yazıdan sonra
    [InlineData(1, 0, false)]    // yazı yarın
    public void UstYaziTarihleri(int yaziFarki, int toplantiFarki, bool gecerli)
    {
        var sonuc = YazismaKurallari.UstYaziHatasi(Bugun.AddDays(yaziFarki), Bugun.AddDays(toplantiFarki), Saat, Bugun, 1);

        Assert.Equal(gecerli ? null : "Toplantı tarihini, saatini ve yazı tarihini kontrol edin.", sonuc);
    }

    [Fact]
    public void UstYazi_BosTarihSaatVeSecim_IletiSirasiKorunur()
    {
        const string tarihIletisi = "Toplantı tarihini, saatini ve yazı tarihini kontrol edin.";
        Assert.Equal(tarihIletisi, YazismaKurallari.UstYaziHatasi(default, Bugun, Saat, Bugun, 1));
        Assert.Equal(tarihIletisi, YazismaKurallari.UstYaziHatasi(Bugun, default, Saat, Bugun, 1));
        Assert.Equal(tarihIletisi, YazismaKurallari.UstYaziHatasi(Bugun, Bugun, null, Bugun, 1));
        Assert.Equal(tarihIletisi, YazismaKurallari.UstYaziHatasi(Bugun, Bugun, null, Bugun, 0)); // önce tarih/saat
        Assert.Equal("Kararı hazır en az bir başvuru seçin.", YazismaKurallari.UstYaziHatasi(Bugun, Bugun, Saat, Bugun, 0));
    }

    [Fact]
    public void GelenYaziTarihiUstYazidanSonraOlamaz_AyniGunOlur()
    {
        Assert.Null(YazismaKurallari.IlgiHatasi([], Bugun));
        Assert.Null(YazismaKurallari.IlgiHatasi([Bugun.AddDays(-3), Bugun], Bugun));
        Assert.Equal("Üst yazı tarihi gelen yazıdan önce olamaz.",
            YazismaKurallari.IlgiHatasi([Bugun.AddDays(-3), Bugun.AddDays(1)], Bugun));
    }

    [Fact]
    public void SecimAyirma_GecerliSecimler()
    {
        var sonuc = YazismaKurallari.SecimAyir(["5:0A0B", "7:"]);

        Assert.NotNull(sonuc);
        Assert.Equal("0A0B", sonuc[5]);
        Assert.Equal("", sonuc[7]); // boş sürüm burada kabul edilir; damga karşılaştırmasında reddedilir
    }

    [Theory]
    [InlineData((string?)null)]
    [InlineData("")]
    [InlineData("5")]
    [InlineData("5:AA:BB")]
    [InlineData("a:AA")]
    [InlineData(":AA")]
    public void SecimAyirma_BozukBicimTumSecimiReddeder(string? bozuk) =>
        Assert.Null(YazismaKurallari.SecimAyir(["1:AA", bozuk]));

    [Fact]
    public void SecimAyirma_TekrarlananKimlikReddedilir() =>
        Assert.Null(YazismaKurallari.SecimAyir(["5:AA", "5:AA"]));

    [Theory]
    [InlineData("00000000000007D1", true)]
    [InlineData("00000000000007d1", false)]  // ekran büyük harfle yazar; birebir karşılaştırılır
    [InlineData("00000000000007D2", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SurumDamgasi(string? surum, bool uyar) =>
        Assert.Equal(uyar, YazismaKurallari.SurumUyuyorMu([0, 0, 0, 0, 0, 0, 0x07, 0xD1], surum));
}
