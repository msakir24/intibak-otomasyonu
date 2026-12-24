using Intibak.Web.Services.Belgeler;

namespace Intibak.Tests.Basvuru;

// BelgeKurallariTestleri'nin kapsamadığı sınır durumları. Dosya içerikleri sentetiktir.
public class BelgeSinirTestleri
{
    private static readonly byte[] Pdf = "%PDF-1.7\n"u8.ToArray();

    [Fact]
    public void AdYoksaYalnizcaPdfHatasiVerir()
    {
        Assert.Contains("Yalnızca PDF", BelgeKurallari.DosyaHatasi(null, 100, Pdf));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(long.MinValue)]
    public void NegatifBoyutBosDosyaSayilir(long boyut)
    {
        Assert.Contains("boş", BelgeKurallari.DosyaHatasi("a.pdf", boyut, Pdf));
    }

    [Theory]
    [InlineData(long.MaxValue)]
    [InlineData(BelgeKurallari.EnBuyukBoyut + 1)]
    public void SinirdanBuyukDosyaReddedilirSinirdakiKabulEdilir(long boyut)
    {
        Assert.Contains("10 MB", BelgeKurallari.DosyaHatasi("a.pdf", boyut, Pdf));
        Assert.Null(BelgeKurallari.DosyaHatasi("a.pdf", BelgeKurallari.EnBuyukBoyut, Pdf));
        Assert.Null(BelgeKurallari.DosyaHatasi("a.pdf", 1, Pdf));
    }

    [Fact]
    public void BosIcerikImzaDenetimindenGecemez()
    {
        Assert.Contains("PDF belgesi değil", BelgeKurallari.DosyaHatasi("a.pdf", 100, ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    public void ImzaTamBesBaytKadarYeterlidir()
    {
        Assert.Null(BelgeKurallari.DosyaHatasi("a.pdf", 100, "%PDF-"u8));
        Assert.Contains("PDF belgesi değil", BelgeKurallari.DosyaHatasi("a.pdf", 100, "%PDF"u8));
    }

    [Theory]
    [InlineData("klasor/gizli.docx.pdf")]
    [InlineData(@"C:\\x\\a.pdf")]
    public void YolIcerenAdUzantiGuvenliAddenAlinir(string ad)
    {
        Assert.Null(BelgeKurallari.DosyaHatasi(ad, 100, Pdf));
    }

    [Fact]
    public void ZararliUzantiYolBolumuGizlenerekGecirilemez()
    {
        // Uzantı, yol bölümleri atıldıktan sonra son parçadan okunur.
        Assert.Contains("Yalnızca PDF", BelgeKurallari.DosyaHatasi("evrak.pdf/calistir.exe", 100, Pdf));
        Assert.Contains("Yalnızca PDF", BelgeKurallari.DosyaHatasi(@"evrak.pdf\calistir.exe", 100, Pdf));
    }

    [Fact]
    public void SinirDegerleriBeklenenAralikta()
    {
        Assert.Equal(30, BelgeKurallari.EnFazlaBelgeSayisi);
        Assert.Equal(10L * 1024 * 1024, BelgeKurallari.EnBuyukBoyut);
        // İstek sınırı dosya sınırından büyük olmalı (form alanları ve çoklu bölüm başlıkları için pay).
        Assert.True(BelgeKurallari.YuklemeIstegiSiniri > BelgeKurallari.EnBuyukBoyut);
    }

    [Fact]
    public void GuvenliAdYalnizKontrolKarakterliVeyaBosAdiBelgePdfYapar()
    {
        Assert.Equal("belge.pdf", BelgeKurallari.GuvenliAd("\u0000\u0001"));
        Assert.Equal("belge.pdf", BelgeKurallari.GuvenliAd(""));
    }

    [Fact]
    public void UzunUzantiliAdKisaltilinca255Asilmaz()
    {
        var ad = BelgeKurallari.GuvenliAd(new string('a', 400) + "." + new string('x', 30));

        Assert.True(ad.Length <= BelgeKurallari.AdEnUzun);
    }
}
