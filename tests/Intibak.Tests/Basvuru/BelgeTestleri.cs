using System.Security.Cryptography;
using System.Text;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Microsoft.Extensions.Options;

namespace Intibak.Tests.Basvuru;

// Dosya içerikleri sentetiktir; gerçek belge kullanılmaz.
public class BelgeKurallariTestleri
{
    private static readonly byte[] Pdf = "%PDF-1.7\n"u8.ToArray();

    [Fact]
    public void GecerliPdfKabulEdilir()
    {
        Assert.Null(BelgeKurallari.DosyaHatasi("transkript.pdf", 1234, Pdf));
        Assert.Null(BelgeKurallari.DosyaHatasi("TRANSKRİPT.PDF", BelgeKurallari.EnBuyukBoyut, Pdf));
    }

    [Theory]
    [InlineData("a.pdf", 0, "boş")]
    [InlineData("a.pdf", BelgeKurallari.EnBuyukBoyut + 1, "10 MB")]
    [InlineData("a.docx", 100, "Yalnızca PDF")]
    [InlineData("a.pdf.exe", 100, "Yalnızca PDF")]
    [InlineData("pdf", 100, "Yalnızca PDF")]
    [InlineData("", 100, "Yalnızca PDF")]
    public void BoyutVeUzantiDenetlenir(string ad, long boyut, string beklenen)
    {
        Assert.Contains(beklenen, BelgeKurallari.DosyaHatasi(ad, boyut, Pdf));
    }

    [Theory]
    [InlineData("MZ\x90\0\x03")]  // çalıştırılabilir dosya
    [InlineData("<html")]
    [InlineData(" %PDF")]          // imza baştan başlamıyor
    [InlineData("%PD")]            // eksik imza
    public void IcerigiPdfOlmayanDosyaReddedilir(string bas)
    {
        Assert.Contains("PDF belgesi değil", BelgeKurallari.DosyaHatasi("sahte.pdf", 100, Encoding.Latin1.GetBytes(bas)));
    }

    [Theory]
    [InlineData(@"C:\Users\ogr\Desktop\transkript.pdf", "transkript.pdf")]
    [InlineData("../../etc/passwd.pdf", "passwd.pdf")]
    [InlineData("ders\tiçeriği\u0000.pdf", "dersiçeriği.pdf")]
    [InlineData("   ", "belge.pdf")]
    [InlineData("klasör/", "belge.pdf")]
    public void GosterimAdiGuvenliHaleGetirilir(string ad, string beklenen)
    {
        Assert.Equal(beklenen, BelgeKurallari.GuvenliAd(ad));
    }

    [Fact]
    public void UzunAdKisaltilirUzantiKorunur()
    {
        var ad = BelgeKurallari.GuvenliAd(new string('a', 400) + ".pdf");
        Assert.Equal(BelgeKurallari.AdEnUzun, ad.Length);
        Assert.EndsWith(".pdf", ad);
    }

    [Fact]
    public void HerTurIcinAdVarVeDegerlerSabit()
    {
        Assert.Equal(Enum.GetValues<BelgeTuru>(), BelgeKurallari.Turler.Select(t => t.Deger));
        Assert.Equal([1, 2, 3, 4], Enum.GetValues<BelgeTuru>().Select(t => (int)t));
        Assert.Equal([1, 2, 3, 4], Enum.GetValues<BelgeKontrolDurumu>().Select(t => (int)t));
        Assert.Equal([1, 2, 3], BelgeKurallari.OgrenciTurleri.Select(t => (int)t.Deger));
        Assert.Equal("Otomatik kontrol yapılmadı", BelgeKurallari.KontrolAdi(BelgeKontrolDurumu.KontrolEdilmedi));
    }

    [Fact]
    public async Task KapaliKontrolBelgeyiKontrolEdilmediOlarakIsaretler()
    {
        var (durum, not) = await new KapaliBelgeKontrolu().KontrolEtAsync(BelgeTuru.Transkript, new MemoryStream(Pdf), TestContext.Current.CancellationToken);
        Assert.Equal(BelgeKontrolDurumu.KontrolEdilmedi, durum);
        Assert.NotNull(not);
    }
}

// Geçici bir klasörde çalışır; test sonunda klasör silinir.
public sealed class DiskBelgeDeposuTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "intibak-test-" + Guid.NewGuid().ToString("N"));
    private readonly DiskBelgeDeposu _depo;

    public DiskBelgeDeposuTestleri() =>
        _depo = new DiskBelgeDeposu(Options.Create(new BelgeDeposuSecenekleri { Klasor = _klasor }));

    public void Dispose() => Directory.Delete(_klasor, recursive: true);

    [Fact]
    public async Task KaydedilenIcerikAyniOkunurVeOzetiDogru()
    {
        var icerik = Encoding.ASCII.GetBytes("%PDF-1.4 sentetik içerik " + new string('x', 200_000));

        var (depoAdi, boyut, sha) = await _depo.KaydetAsync(new MemoryStream(icerik), TestContext.Current.CancellationToken);

        Assert.Matches("^[0-9a-f]{32}\\.pdf$", depoAdi);
        Assert.Equal(icerik.Length, boyut);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(icerik)), sha);
        await using var okunan = _depo.Ac(depoAdi);
        using var bellek = new MemoryStream();
        await okunan.CopyToAsync(bellek, TestContext.Current.CancellationToken);
        Assert.Equal(icerik, bellek.ToArray());
    }

    [Fact]
    public async Task HerKayitFarkliAdAlir()
    {
        var a = await _depo.KaydetAsync(new MemoryStream(Pdf()), TestContext.Current.CancellationToken);
        var b = await _depo.KaydetAsync(new MemoryStream(Pdf()), TestContext.Current.CancellationToken);
        Assert.NotEqual(a.DepoAdi, b.DepoAdi);
        Assert.Equal(a.Sha256, b.Sha256);
    }

    [Fact]
    public async Task SilinenDosyaKalmazVeIkinciSilmeHataVermez()
    {
        var (depoAdi, _, _) = await _depo.KaydetAsync(new MemoryStream(Pdf()), TestContext.Current.CancellationToken);

        _depo.Sil(depoAdi);
        _depo.Sil(depoAdi);

        Assert.Empty(Directory.GetFiles(_klasor));
    }

    [Theory]
    [InlineData("../../gizli.pdf")]
    [InlineData(@"..\..\Windows\win.ini")]
    [InlineData("0123456789abcdef0123456789abcdef.exe")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF.pdf")]
    [InlineData("")]
    public void DepoAdiBicimDisindaysaKlasorDisinaCikilamaz(string depoAdi)
    {
        Assert.Throws<ArgumentException>(() => _depo.Ac(depoAdi));
        Assert.Throws<ArgumentException>(() => _depo.Sil(depoAdi));
    }

    private static byte[] Pdf() => "%PDF-1.7 sentetik"u8.ToArray();
}
