using Intibak.Web.Services.Ciktilar;
using Intibak.Web.ViewModels;

namespace Intibak.Tests.Panel;

public sealed class BelgeAyarlariFormTestleri
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void TamOlarakBirBaskanIster(bool birinci, bool ikinci)
    {
        var form = Sablon();
        form.Uyeler = [Uye(1, birinci), Uye(2, ikinci)];
        Assert.Contains(form.Dogrula(uyeZorunlu: true).Hatalar, hata => hata.Contains("tam olarak bir başkan"));
    }

    [Theory]
    [InlineData(" örnek üye 1 ", "ikinci@example.test")]
    [InlineData("Örnek Üye 2", "UYE1@example.test")]
    public void YinelenenAdVeyaEpostayiReddeder(string ad, string eposta)
    {
        var form = Sablon();
        var ikinci = Uye(2);
        ikinci.AdSoyad = ad;
        ikinci.Eposta = eposta;
        form.Uyeler = [Uye(1, true), ikinci];
        Assert.Contains(form.Dogrula(uyeZorunlu: true).Hatalar, hata => hata.Contains("tekrar ediyor"));
    }

    [Theory]
    [InlineData("{TOPLANTI_TARIHI")]
    [InlineData("{{TOPLANTI_TARIHI}}")]
    [InlineData("{IZINSIZ}")]
    [InlineData("<b>Metin</b>")]
    [InlineData("Denetim\tkarakteri")]
    public void GecersizGovdeMetniniReddeder(string govde)
    {
        var form = Sablon();
        form.Govde = govde;
        form.Uyeler = [Uye(1, true)];
        Assert.Contains(form.Dogrula(uyeZorunlu: true).Hatalar, hata => hata.StartsWith("Gövde"));
    }

    [Theory]
    [InlineData("eposta.example.test")]
    [InlineData("gecersiz eposta@example.test")]
    [InlineData("uye@@example.test")]
    public void GecersizEpostayiReddeder(string eposta)
    {
        var form = Sablon();
        var baskan = Uye(1, true);
        baskan.Eposta = eposta;
        form.Uyeler = [baskan];
        Assert.Contains(form.Dogrula(uyeZorunlu: true).Hatalar, hata => hata.Contains("geçerli bir e-posta"));
    }

    [Fact]
    public void WindowsSatirSonlariniVeOnIkiUyeyiKabulEder()
    {
        var form = Sablon();
        form.Govde = "İlk satır\r\nİkinci satır {TOPLANTI_TARIHI}";
        form.Uyeler = Enumerable.Range(1, BelgeAyarlariIcerigi.UyeSiniri).Select(i => Uye(i, i == 1)).ToList();
        var (icerik, hatalar) = form.Dogrula(uyeZorunlu: true);
        Assert.Empty(hatalar);
        Assert.Equal("İlk satır\nİkinci satır {TOPLANTI_TARIHI}", icerik.Sablon.Govde);
        Assert.Equal(12, icerik.Uyeler.Count);

        form.Uyeler.Add(Uye(13));
        Assert.Contains(form.Dogrula(uyeZorunlu: true).Hatalar, hata => hata.Contains("En fazla 12"));
    }

    private static BelgeAyarlariForm Sablon() => BelgeAyarlariForm.Olustur(BelgeAyarlariIcerigi.Varsayilan, null);

    private static KomisyonUyesiForm Uye(int no, bool baskan = false) => new()
    {
        Unvan = "Dr.", AdSoyad = $"Örnek Üye {no}", Eposta = $"uye{no}@example.test", Baskan = baskan,
    };
}
