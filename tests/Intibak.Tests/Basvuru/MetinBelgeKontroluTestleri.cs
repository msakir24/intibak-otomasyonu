using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Intibak.Tests.Basvuru;

public sealed class MetinBelgeKontroluTestleri
{
    private const string Dolgu = " Bu satır yalnızca sentetik deneme verisidir ve yeterli uzunlukta metin sağlar; gerçek kişi içermez.";

    [Theory]
    [InlineData(BelgeTuru.Transkript, "NOT DURUM BELGESİ Öğrenci: AYŞE IŞIK ÇİÇEK", "Ayşe Işık Çiçek", 0)]
    [InlineData(BelgeTuru.Transkript, "TRANSKRIPT Ogrenci: AYSE ISIK CICEK", "Ayşe Işık Çiçek", 0)]
    [InlineData(BelgeTuru.Transkript, "TRANSKRİPT Öğrenci: Mehmet Demir", "Ayşe Çiçek", 1)]
    [InlineData(BelgeTuru.Transkript, "Elektrik faturası Ayşe Çiçek", "Ayşe Çiçek", 1)]
    [InlineData(BelgeTuru.DersIcerigi, "Ders içeriği: veri yapıları, 14 hafta", "Ayşe Çiçek", 0)]
    [InlineData(BelgeTuru.DersIcerigi, "Elektrik faturası", null, 1)]
    public void TurVeAdKontrolu(BelgeTuru tur, string metin, string? sahibi, int beklenenSorun) =>
        Assert.Equal(beklenenSorun, MetinBelgeKontrolu.Degerlendir(tur, metin + Dolgu, sahibi)!.Count);

    [Fact]
    public void KisaMetinDegerlendirilmez() =>
        Assert.Null(MetinBelgeKontrolu.Degerlendir(BelgeTuru.Transkript, "1 2 3", "Ayşe Çiçek"));

    [Fact]
    public async Task OkunamayanDosyaEngellenmez()
    {
        var (durum, not) = await new MetinBelgeKontrolu().KontrolEtAsync(BelgeTuru.Transkript,
            new MemoryStream("bozuk"u8.ToArray()), TestContext.Current.CancellationToken, "Ayşe Çiçek");

        Assert.Equal(BelgeKontrolDurumu.KontrolEdilmedi, durum);
        Assert.False(not!.StartsWith(MetinBelgeKontrolu.UyariOneki, StringComparison.Ordinal));
    }

    [Fact]
    public async Task YanlisKisininBelgesiUyariAlirAmaGecmediOlmaz()
    {
        using var akis = Pdf("TRANSCRIPT Student: John Sample. Synthetic test data only, long enough to be evaluated by the check.");

        var (durum, not) = await new MetinBelgeKontrolu().KontrolEtAsync(BelgeTuru.Transkript, akis,
            TestContext.Current.CancellationToken, "Ayşe Çiçek");

        Assert.Equal(BelgeKontrolDurumu.KontrolEdilmedi, durum);
        Assert.Equal(not, BelgeKurallari.KontrolMetni(durum, not));
        Assert.Contains("adınız ve soyadınız bulunamadı", not);
    }

    [Fact]
    public async Task DogruBelgeGecer()
    {
        using var akis = Pdf("TRANSCRIPT Student: Ayse Cicek. Synthetic test data only, long enough to be evaluated by the check.");

        var (durum, _) = await new MetinBelgeKontrolu().KontrolEtAsync(BelgeTuru.Transkript, akis,
            TestContext.Current.CancellationToken, "Ayşe Çiçek");

        Assert.Equal(BelgeKontrolDurumu.Gecti, durum);
    }

    private static MemoryStream Pdf(string metin)
    {
        if (OperatingSystem.IsWindows()) PdfSharp.Fonts.GlobalFontSettings.UseWindowsFontsUnderWindows = true;
        using var belge = new PdfDocument();
        var sayfa = belge.AddPage();
        using (var cizim = XGraphics.FromPdfPage(sayfa))
        {
            var yazi = new XFont("Arial", 8);
            cizim.DrawString(metin, yazi, XBrushes.Black, new XPoint(20, 40));
        }
        var akis = new MemoryStream();
        belge.Save(akis, false);
        akis.Position = 0;
        return akis;
    }
}
