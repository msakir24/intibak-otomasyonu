using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;

namespace Intibak.Tests.Yetkilendirme;

// Girişten sonraki alan ve dönüş adresi; personel hesabı kuralları. Veritabanı kullanılmaz.
public class GirisYonlendirmesiTestleri
{
    [Theory]
    [InlineData(Roller.Ogrenci, KullaniciAlani.Ogrenci)]
    [InlineData(Roller.KomisyonUyesi, KullaniciAlani.Bolum)]
    [InlineData(Roller.KomisyonBaskani, KullaniciAlani.Bolum)]
    [InlineData(Roller.BolumBaskani, KullaniciAlani.Bolum)]
    [InlineData(Roller.SistemYoneticisi, KullaniciAlani.Yonetim)] // personel hesap ekranı (Areas/Yonetim)
    [InlineData("Bilinmeyen", KullaniciAlani.Yok)]
    public void TekRollüHesabinAlani(string rol, KullaniciAlani beklenen)
    {
        Assert.Equal(beklenen, GirisYonlendirmesi.Alan([rol]));
    }

    [Fact]
    public void RolsuzVeyaCokRolluHesapGirisYapamaz()
    {
        Assert.Equal(KullaniciAlani.Yok, GirisYonlendirmesi.Alan([]));
        Assert.Equal(KullaniciAlani.Yok, GirisYonlendirmesi.Alan([Roller.Ogrenci, Roller.KomisyonUyesi]));
        Assert.Equal(KullaniciAlani.Yok, GirisYonlendirmesi.Alan([Roller.KomisyonUyesi, Roller.KomisyonBaskani]));
    }

    [Theory]
    [InlineData("/Ogrenci", KullaniciAlani.Ogrenci, true)]
    [InlineData("/Ogrenci/Profilim", KullaniciAlani.Ogrenci, true)]
    [InlineData("/ogrenci/basvurularim?x=1", KullaniciAlani.Ogrenci, true)]
    [InlineData("~/Ogrenci/Mufredat", KullaniciAlani.Ogrenci, true)]
    [InlineData("/OgrenciX", KullaniciAlani.Ogrenci, false)]
    [InlineData("/Bolum", KullaniciAlani.Ogrenci, false)]
    [InlineData("/Bolum/AnaSayfa", KullaniciAlani.Bolum, true)]
    [InlineData("/Bolum#bolum", KullaniciAlani.Bolum, true)]
    [InlineData("/Ogrenci/Profilim", KullaniciAlani.Bolum, false)]
    [InlineData("/Hesap/Giris", KullaniciAlani.Bolum, false)]
    [InlineData("", KullaniciAlani.Bolum, false)]
    [InlineData(null, KullaniciAlani.Ogrenci, false)]
    [InlineData("/Ogrenci", KullaniciAlani.Yok, false)]
    [InlineData("/Yonetim", KullaniciAlani.Yonetim, true)]
    [InlineData("/Yonetim/PersonelHesaplari?x=1", KullaniciAlani.Yonetim, true)]
    [InlineData("/YonetimX", KullaniciAlani.Yonetim, false)]
    [InlineData("/Bolum", KullaniciAlani.Yonetim, false)]
    [InlineData("/Ogrenci", KullaniciAlani.Yonetim, false)]
    [InlineData("/Yonetim", KullaniciAlani.Bolum, false)]
    [InlineData("/Yonetim", KullaniciAlani.Ogrenci, false)]
    public void DonusAdresiYalnizcaKendiAlanindaKullanilir(string? adres, KullaniciAlani alan, bool beklenen)
    {
        Assert.Equal(beklenen, GirisYonlendirmesi.AlanaAitMi(adres, alan));
    }

    // ---- Personel hesabı kuralları ----

    [Fact]
    public void YalnizcaPersonelRolleriAtanabilir()
    {
        Assert.Equal([Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani], PersonelHesapKurallari.AtanabilirRoller);
        Assert.False(PersonelHesapKurallari.AtanabilirMi(Roller.Ogrenci));
        Assert.False(PersonelHesapKurallari.AtanabilirMi(Roller.SistemYoneticisi));
        Assert.False(PersonelHesapKurallari.AtanabilirMi(null));
        Assert.False(PersonelHesapKurallari.AtanabilirMi("komisyonuyesi")); // ad birebir olmalı
    }

    [Fact]
    public void EklemeHatalariBirlikteListelenir()
    {
        Assert.Empty(PersonelHesapKurallari.EklemeHatalari("10001", "Test Personel", Roller.KomisyonUyesi));
        Assert.Equal(3, PersonelHesapKurallari.EklemeHatalari(" ", "", Roller.Ogrenci).Count);
        Assert.Single(PersonelHesapKurallari.EklemeHatalari("100 01", "Test", Roller.BolumBaskani));
        Assert.Single(PersonelHesapKurallari.EklemeHatalari("10001", new string('a', 151), Roller.BolumBaskani));
    }

    [Fact]
    public void PersonelHesabiTekPersonelRoluOlanHesaptir()
    {
        Assert.True(PersonelHesapKurallari.PersonelHesabiMi([Roller.BolumBaskani]));
        Assert.False(PersonelHesapKurallari.PersonelHesabiMi([Roller.Ogrenci]));
        Assert.False(PersonelHesapKurallari.PersonelHesabiMi([Roller.SistemYoneticisi]));
        Assert.False(PersonelHesapKurallari.PersonelHesabiMi([]));
        Assert.False(PersonelHesapKurallari.PersonelHesabiMi([Roller.KomisyonUyesi, Roller.BolumBaskani]));
    }
}
