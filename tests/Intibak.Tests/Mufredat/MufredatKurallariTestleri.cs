using Intibak.Web.Domain;
using Intibak.Web.Services;

namespace Intibak.Tests.Mufredat;

public class MufredatKurallariTestleri
{
    private static readonly DateTime Zaman = new(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc);
    private const string Kaynak = "https://bologna.selcuk.edu.tr/tr/DersDetay/ornek"; // sentetik

    [Theory]
    [InlineData(1, true)]
    [InlineData(8, true)]
    [InlineData(0, false)]
    [InlineData(9, false)]
    [InlineData(-1, false)]
    public void YariyilBirIleSekizArasindadir(int yariyil, bool beklenen)
    {
        Assert.Equal(beklenen, MufredatKurallari.YariyilGecerliMi(yariyil));
    }

    [Fact]
    public void AlinmamisIcerikTamamenBostur()
    {
        Assert.Null(MufredatKurallari.IcerikTutarsizligi(IcerikDurumu.Alinmadi, null, null, null));
        Assert.NotNull(MufredatKurallari.IcerikTutarsizligi(IcerikDurumu.Alinmadi, "metin", null, null));
        Assert.NotNull(MufredatKurallari.IcerikTutarsizligi(IcerikDurumu.Alinmadi, null, Kaynak, null));
        Assert.NotNull(MufredatKurallari.IcerikTutarsizligi(IcerikDurumu.Alinmadi, null, null, Zaman));
    }

    [Theory]
    [InlineData(IcerikDurumu.Mevcut)]
    [InlineData(IcerikDurumu.Eksik)]
    public void MevcutVeEksikIcerikMetinVeKaynakIster(IcerikDurumu durum)
    {
        Assert.Null(MufredatKurallari.IcerikTutarsizligi(durum, "1. hafta: giriş", Kaynak, Zaman));
        Assert.Contains("boş olamaz", MufredatKurallari.IcerikTutarsizligi(durum, "  ", Kaynak, Zaman));
        Assert.Contains("kaynağı", MufredatKurallari.IcerikTutarsizligi(durum, "metin", null, Zaman));
        Assert.Contains("kaynağı", MufredatKurallari.IcerikTutarsizligi(durum, "metin", Kaynak, null));
    }

    [Fact]
    public void KaynaktaOlmayanIcerikUydurulmaz_NereyeBakildigiKorunur()
    {
        Assert.Null(MufredatKurallari.IcerikTutarsizligi(IcerikDurumu.Yok, null, Kaynak, Zaman));
        Assert.Contains("boş olmalıdır", MufredatKurallari.IcerikTutarsizligi(IcerikDurumu.Yok, "uydurma içerik", Kaynak, Zaman));
        Assert.Contains("kaynağı", MufredatKurallari.IcerikTutarsizligi(IcerikDurumu.Yok, null, null, Zaman));
    }

    [Fact]
    public void GecersizIcerikDurumuReddedilir()
    {
        Assert.NotNull(MufredatKurallari.IcerikTutarsizligi((IcerikDurumu)9, null, Kaynak, Zaman));
    }

    [Theory]
    [InlineData("4", "6", true)]
    [InlineData("GİRİŞİMCİLİK UYGULAMALARI", "GİRİŞİMCİLİK VE PROJE YÖNETİMİ", true)]
    [InlineData("4", " 4 ", false)]
    [InlineData("İSTATİSTİK VE OLASILIK", "iSTATİSTİK VE OLASILIK", false)] // yalnızca harf büyüklüğü (Turkish_CI_AS)
    [InlineData("SINIF", "sınıf", false)]
    public void KaynakFarkiYalnizcaFarkliDegerlerdeKaydedilir(string esas, string karsi, bool farkli)
    {
        Assert.Equal(farkli, MufredatKurallari.KaynakFarkiHatasi(esas, karsi) is null);
    }

    [Fact]
    public void EnumDegerleriVeritabaniIcinSabittir()
    {
        Assert.Equal([1, 2, 3, 4], Enum.GetValues<IcerikDurumu>().Select(d => (int)d));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], Enum.GetValues<KaynakFarkiAlani>().Select(a => (int)a));
        Assert.Equal(IcerikDurumu.Alinmadi, new Ders { Kod = "TST", Ad = "Sentetik" }.IcerikDurumu);
    }
}
