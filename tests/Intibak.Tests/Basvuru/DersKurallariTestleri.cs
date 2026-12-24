using Intibak.Web.Domain;
using Intibak.Web.Services;

namespace Intibak.Tests.Basvuru;

public class DersKurallariTestleri
{
    [Theory]
    [InlineData("3", 3)]
    [InlineData(" 4,5 ", 4.5)]
    [InlineData("4.5", 4.5)]
    [InlineData("0", 0)]
    [InlineData("7,25", 7.25)]
    [InlineData("999,99", 999.99)]
    public void KrediAktsAyristirilir(string metin, double beklenen)
    {
        var (deger, hata) = DersKurallari.KrediAktsCoz(metin);
        Assert.Null(hata);
        Assert.Equal((decimal)beklenen, deger);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BosKrediAktsHataDegildir(string? metin)
    {
        Assert.Equal((null, null), DersKurallari.KrediAktsCoz(metin));
    }

    [Theory]
    [InlineData("-3")]
    [InlineData("3,456")]  // yuvarlanmaz
    [InlineData("1000")]
    [InlineData("1.000,5")]
    [InlineData("3,")]
    [InlineData(",5")]
    [InlineData("üç")]
    [InlineData("1e2")]
    [InlineData("٣")]       // ASCII dışı rakam
    public void GecersizKrediAktsReddedilir(string metin)
    {
        var (deger, hata) = DersKurallari.KrediAktsCoz(metin);
        Assert.Null(deger);
        Assert.NotNull(hata);
    }

    [Fact]
    public void NotListesiKullaniciKararinaUyar()
    {
        Assert.Equal(["AA", "BA", "BB", "CB", "CC", "DC", "FF", "F", "NotsuzBasarili"], Enum.GetValues<HarfNotu>().Select(h => h.ToString()));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9], Enum.GetValues<HarfNotu>().Select(h => (int)h));
        Assert.Equal("Notsuz başarılı (Geçti)", DersKurallari.Ad(HarfNotu.NotsuzBasarili));
        Assert.Equal(Enum.GetValues<HarfNotu>(), DersKurallari.HarfNotlari.Select(h => h.Deger));
        Assert.Equal("DC (şartlı geçiş)", DersKurallari.Ad(HarfNotu.DC));
        Assert.Equal("F (devamsız, başarısız)", DersKurallari.Ad(HarfNotu.F));
    }

    [Theory]
    [InlineData(HarfNotu.AA, false)]
    [InlineData(HarfNotu.CC, false)]
    [InlineData(HarfNotu.DC, false)] // şartlı geçiş başarısız değildir
    [InlineData(HarfNotu.FF, true)]
    [InlineData(HarfNotu.F, true)]
    [InlineData(HarfNotu.NotsuzBasarili, false)]
    public void BasarisizNotlar(HarfNotu not, bool beklenen)
    {
        Assert.Equal(beklenen, DersKurallari.BasarisizMi(not));
    }

    [Fact]
    public void GosterimBicimi()
    {
        Assert.Equal("3", DersKurallari.Yaz(3m));
        Assert.Equal("4,5", DersKurallari.Yaz(4.50m));
    }

    // ---- R8: haftalık ders saati (ders formu) ----

    [Theory]
    [InlineData("1", 1)]
    [InlineData(" 3 ", 3)]
    [InlineData("12", 12)]
    [InlineData("255", 255)]
    [InlineData("007", 7)]
    public void HaftalikSaatAyristirilir(string metin, int beklenen)
    {
        var (deger, hata) = DersKurallari.HaftalikSaatCoz(metin);
        Assert.Null(hata);
        Assert.Equal((byte?)beklenen, deger);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("-3")]
    [InlineData("2,5")]
    [InlineData("2.5")]
    [InlineData("256")]
    [InlineData("1000")]
    [InlineData("üç")]
    [InlineData("3s")]
    [InlineData("1e2")]
    [InlineData("+3")]
    [InlineData("٣")] // ASCII olmayan rakam
    public void GecersizHaftalikSaatReddedilir(string metin)
    {
        var (deger, hata) = DersKurallari.HaftalikSaatCoz(metin);
        Assert.Null(deger);
        Assert.Equal("1 ile 255 arasında bir tam sayı girin (ör. 3).", hata);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BosHaftalikSaatHataDegildir(string? metin)
    {
        Assert.Equal((null, null), DersKurallari.HaftalikSaatCoz(metin));
    }

    [Fact]
    public void AktsYoksaHaftalikSaatGerekir()
    {
        Assert.True(DersKurallari.AktsVeyaSaatVar(5m, null));   // AKTS varsa saat zorunlu değil
        Assert.True(DersKurallari.AktsVeyaSaatVar(0m, null));   // AKTS 0 da girilmiş bir değerdir
        Assert.True(DersKurallari.AktsVeyaSaatVar(null, 3));
        Assert.True(DersKurallari.AktsVeyaSaatVar(5m, 3));
        Assert.False(DersKurallari.AktsVeyaSaatVar(null, null));
    }
}
