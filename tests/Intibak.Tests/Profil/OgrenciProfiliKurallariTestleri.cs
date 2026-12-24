using Intibak.Web.Domain;
using Intibak.Web.Services;

namespace Intibak.Tests.Profil;

// Telefon numaraları sentetiktir.
public class OgrenciProfiliKurallariTestleri
{
    [Theory]
    [InlineData("5321234567", "5321234567")]
    [InlineData("05321234567", "5321234567")]
    [InlineData("0532 123 45 67", "5321234567")]
    [InlineData(" 0 (532) 123-45-67 ", "5321234567")]
    [InlineData("+90 532 123 45 67", "5321234567")]
    [InlineData("905321234567", "5321234567")]
    [InlineData("532.123.45.67", "5321234567")]
    public void TelefonNormallestirilir(string girdi, string beklenen)
    {
        Assert.Equal(beklenen, OgrenciProfiliKurallari.TelefonuNormallestir(girdi));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0332 223 10 00")] // sabit hat: 5 ile başlamıyor
    [InlineData("532123456")]      // 9 rakam
    [InlineData("53212345678")]    // 11 rakam, başında 0 yok
    [InlineData("005321234567")]
    [InlineData("+1 532 123 45 67")]
    [InlineData("+05321234567")]
    [InlineData("0532 123 45 6a")]
    [InlineData("٠٥٣٢١٢٣٤٥٦٧")] // ASCII dışı rakamlar
    [InlineData("0532/123/45/67")]
    public void GecersizTelefonReddedilir(string? girdi)
    {
        Assert.Null(OgrenciProfiliKurallari.TelefonuNormallestir(girdi));
    }

    [Fact]
    public void TelefonGosterimBicimi()
    {
        Assert.Equal("0 532 123 45 67", OgrenciProfiliKurallari.TelefonuBicimle("5321234567"));
    }

    [Fact]
    public void BicimlenmisTelefonYenidenAyniDegereDoner()
    {
        var bicimli = OgrenciProfiliKurallari.TelefonuBicimle("5321234567");
        Assert.Equal("5321234567", OgrenciProfiliKurallari.TelefonuNormallestir(bicimli));
    }

    [Theory]
    [InlineData(1975, true)]
    [InlineData(2026, true)]
    [InlineData(1974, false)]
    [InlineData(2027, false)] // gelecek yıl
    [InlineData(0, false)]
    public void GirisYiliAraligi(int yil, bool beklenen)
    {
        Assert.Equal(beklenen, OgrenciProfiliKurallari.GirisYiliGecerliMi(yil, buYil: 2026));
    }

    [Fact]
    public void HerGirisVeOgretimTuruIcinAdVar()
    {
        Assert.Equal(Enum.GetValues<GirisTuru>().Order(), OgrenciProfiliKurallari.GirisTurleri.Select(g => g.Deger).Order());
        Assert.Equal(Enum.GetValues<OgretimTuru>(), OgrenciProfiliKurallari.OgretimTurleri.Select(o => o.Deger));
        Assert.Equal("Dikey geçiş (DGS)", OgrenciProfiliKurallari.Ad(GirisTuru.DikeyGecis));
    }

    [Fact]
    public void EnumDegerleriVeritabaniIcinSabittir()
    {
        Assert.Equal([1, 2, 3, 4, 5, 6], Enum.GetValues<GirisTuru>().Select(g => (int)g));
        Assert.Equal(1, (int)OgretimTuru.Normal);
    }
}
