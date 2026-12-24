using Intibak.Web.Domain;
using Intibak.Web.Services;

namespace Intibak.Tests.Basvuru;

public class BasvuruKurallariTestleri
{
    // Md. 6: Ağustos–Ocak Güz, Şubat–Temmuz Bahar; akademik yıl başladığı takvim yılıyla tutulur.
    [Theory]
    [InlineData(2026, 8, 1, 2026, DonemTuru.Guz)]
    [InlineData(2026, 12, 31, 2026, DonemTuru.Guz)]
    [InlineData(2027, 1, 1, 2026, DonemTuru.Guz)]
    [InlineData(2027, 1, 31, 2026, DonemTuru.Guz)]
    [InlineData(2027, 2, 1, 2026, DonemTuru.Bahar)]
    [InlineData(2027, 7, 31, 2026, DonemTuru.Bahar)]
    [InlineData(2026, 7, 31, 2025, DonemTuru.Bahar)]
    public void DonemGelisTarihindenBelirlenir(int y, int a, int g, int akademikYil, DonemTuru tur)
    {
        Assert.Equal(((short)akademikYil, tur), BasvuruKurallari.DonemBelirle(new DateOnly(y, a, g)));
    }

    [Fact]
    public void DonemAdi()
    {
        Assert.Equal("2026–2027 Güz", BasvuruKurallari.DonemAdi(2026, DonemTuru.Guz));
        Assert.Equal("2025–2026 Bahar", BasvuruKurallari.DonemAdi(2025, DonemTuru.Bahar));
    }

    [Theory]
    [InlineData(2026, 1, 31, 2025, DonemTuru.Guz, true)]
    [InlineData(2026, 2, 1, 2025, DonemTuru.Guz, false)]
    [InlineData(2026, 2, 1, 2025, DonemTuru.Bahar, true)]
    [InlineData(2026, 7, 31, 2025, DonemTuru.Bahar, true)]
    [InlineData(2026, 8, 1, 2025, DonemTuru.Bahar, false)]
    [InlineData(2026, 8, 1, 2026, DonemTuru.Guz, true)]
    public void ArsivDonemiGuncelDegildir(int y, int a, int g, short akademikYil, DonemTuru tur, bool guncel)
    {
        var bugun = new DateOnly(y, a, g);
        Assert.Equal(guncel, BasvuruKurallari.GuncelDonemMi(new Donem { AkademikYil = akademikYil, Tur = tur }, bugun));
        Assert.False(BasvuruKurallari.GuncelDonemMi(null, bugun));
    }

    [Theory]
    [InlineData(2026, 1, "M-2026-00001")]
    [InlineData(2026, 42, "M-2026-00042")]
    [InlineData(2027, 99_999, "M-2027-99999")]
    public void BasvuruNoBicimi(int yil, int sira, string beklenen)
    {
        var no = BasvuruKurallari.BasvuruNo(yil, sira);
        Assert.Equal(beklenen, no);
        Assert.Equal(sira, BasvuruKurallari.BasvuruNoSirasi(no));
        Assert.StartsWith(BasvuruKurallari.BasvuruNoOneki(yil), no);
    }

    [Theory]
    [InlineData(2026, 0)]
    [InlineData(2026, 100_000)]
    [InlineData(999, 1)]
    public void BasvuruNoAralikDisiReddedilir(int yil, int sira)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BasvuruKurallari.BasvuruNo(yil, sira));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("M-2026-0001")]
    [InlineData("Y-2026-00001")]
    [InlineData("M-2026-0000a")]
    [InlineData("M-2026+00001")]
    [InlineData("M-2026--0001")]
    public void BicimeUymayanNumaraninSirasiYok(string? no)
    {
        Assert.Null(BasvuruKurallari.BasvuruNoSirasi(no));
    }

    [Fact]
    public void SabitUzunlukluNumaralarinMetinSirasiSayiSirasiylaAynidir()
    {
        string[] numaralar = [BasvuruKurallari.BasvuruNo(2026, 9), BasvuruKurallari.BasvuruNo(2026, 10), BasvuruKurallari.BasvuruNo(2026, 100)];
        Assert.Equal(numaralar, numaralar.OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void YalnizcaTaslakDegistirilebilir()
    {
        Assert.True(BasvuruKurallari.DegistirilebilirMi(BasvuruDurumu.Taslak));
        Assert.All(Enum.GetValues<BasvuruDurumu>().Where(d => d != BasvuruDurumu.Taslak),
            d => Assert.False(BasvuruKurallari.DegistirilebilirMi(d)));
    }

    [Fact]
    public void KomisyonunIcAsamalariOgrenciyeGosterilmez()
    {
        Assert.Equal("Taslak", BasvuruKurallari.OgrenciyeDurum(BasvuruDurumu.Taslak));
        var gonderilmis = Enum.GetValues<BasvuruDurumu>().Where(d => d != BasvuruDurumu.Taslak)
            .Select(BasvuruKurallari.OgrenciyeDurum).Distinct();
        Assert.Equal(["Gönderildi, değerlendiriliyor"], gonderilmis);
    }

    [Fact]
    public void DurumDegerleriVeritabaniIcinSabittir()
    {
        Assert.Equal([1, 2, 3, 4, 5, 6], Enum.GetValues<BasvuruDurumu>().Select(d => (int)d));
        Assert.Equal([1, 2], Enum.GetValues<DonemTuru>().Select(d => (int)d));
    }
}
