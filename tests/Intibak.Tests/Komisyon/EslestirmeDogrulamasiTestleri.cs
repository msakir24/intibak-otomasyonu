using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;

namespace Intibak.Tests.Komisyon;

// Sentetik eşleştirme verisi; ders kodları gerçek değildir. Transkript dersleri 1–5 (5 talep dışı), bölüm dersleri 101–104.
public class EslestirmeDogrulamasiTestleri
{
    private static EslestirmeBaglami Baglam(int[]? digerKaynaklar = null, int[]? digerHedefler = null) => new(
        new HashSet<int> { 1, 2, 3, 4 },
        new Dictionary<int, string> { [1] = "K1", [2] = "K2", [3] = "K3", [4] = "K4", [5] = "K5" },
        new Dictionary<int, string> { [101] = "B101", [102] = "B102", [103] = "B103", [104] = "B104" },
        (digerKaynaklar ?? []).ToHashSet(),
        (digerHedefler ?? []).ToHashSet());

    private static IReadOnlyList<string> Hatalar(int[] kaynaklar, int[] hedefler, MuafiyetKarari? karar = null, EslestirmeBaglami? baglam = null) =>
        EslestirmeDogrulamasi.Hatalar(new EslestirmeTalebi(null, kaynaklar, hedefler, karar), baglam ?? Baglam());

    [Theory]
    [InlineData(new[] { 1 }, new[] { 101 })]           // 1:1
    [InlineData(new[] { 1 }, new[] { 101, 102 })]      // 1:2
    [InlineData(new[] { 1, 2 }, new[] { 101 })]        // N:1
    [InlineData(new[] { 1, 2, 3 }, new[] { 101 })]     // N:1
    [InlineData(new[] { 1 }, new int[0])]              // 1:0
    public void IzinliBicimlerKabulEdilir(int[] kaynaklar, int[] hedefler) => Assert.Empty(Hatalar(kaynaklar, hedefler));

    [Fact]
    public void BirIkideEnFazlaIkiHedefOlur()
    {
        var hata = Assert.Single(Hatalar([1], [101, 102, 103]));
        Assert.Contains("en fazla 2 bölüm dersine", hata);
    }

    [Theory]
    [InlineData(new[] { 1, 2 }, new int[0])]          // N:0
    [InlineData(new[] { 1, 2 }, new[] { 101, 102 })]  // N:2
    public void CokluKaynakTamBirHedefIster(int[] kaynaklar, int[] hedefler) =>
        Assert.Contains(Hatalar(kaynaklar, hedefler), h => h.Contains("(N:1)"));

    [Fact]
    public void KaynaksizEslestirmeOlmaz() =>
        Assert.Contains("Eşleştirmede en az bir öğrenci dersi olmalı.", Hatalar([], [101]));

    [Fact]
    public void KarsiligiOlmayanDersYalnizcaMuafDegilAlir()
    {
        Assert.Empty(Hatalar([1], [], MuafiyetKarari.MuafDegil));
        Assert.Empty(Hatalar([1], []));
        Assert.Contains("Karşılığı olmayan ders yalnızca “Muaf değil” olarak kapatılır.", Hatalar([1], [], MuafiyetKarari.AA));
        Assert.Contains("Karşılığı olmayan ders yalnızca “Muaf değil” olarak kapatılır.", Hatalar([1], [], MuafiyetKarari.M));
    }

    [Fact]
    public void HedefliEslestirmeHerKarariAlabilir()
    {
        foreach (var karar in Enum.GetValues<MuafiyetKarari>()) Assert.Empty(Hatalar([1], [101], karar));
        Assert.Contains("Geçersiz karar.", Hatalar([1], [101], (MuafiyetKarari)99));
    }

    [Fact]
    public void KaynakYalnizcaTalepEdilenDerstir()
    {
        Assert.Contains("K5: öğrencinin muafiyet talep ettiği dersler arasında değil.", Hatalar([5], [101]));
        Assert.Contains("#9: öğrencinin transkript dersleri arasında değil.", Hatalar([9], [101]));
    }

    [Fact]
    public void HedefBasvurununMufredatindandir() =>
        Assert.Contains("#900: başvurunun müfredatındaki dersler arasında değil.", Hatalar([1], [900]));

    [Fact]
    public void DersBaskaEslestirmedeKullanilamaz()
    {
        var baglam = Baglam(digerKaynaklar: [1], digerHedefler: [101]);
        Assert.Contains("K1: başka bir eşleştirmede kullanılmış.", Hatalar([1], [102], baglam: baglam));
        Assert.Contains("B101: başka bir eşleştirmede kullanılmış.", Hatalar([2], [101], baglam: baglam));
    }

    [Fact]
    public void AyniDersIkiKezSecilemez()
    {
        Assert.Contains("Aynı öğrenci dersi eşleştirmede birden fazla kez seçilmiş.", Hatalar([1, 1], [101]));
        Assert.Contains("Aynı bölüm dersi eşleştirmede birden fazla kez seçilmiş.", Hatalar([1], [101, 101]));
    }
}
