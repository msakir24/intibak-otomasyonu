using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;

namespace Intibak.Tests.Basvuru;

public sealed class TranskriptOkuyucuTestleri
{
    [Fact]
    public void BaslikSirasinaGoreKrediVeAktsDolar()
    {
        var satirlar = TranskriptOkuyucu.Ayristir(
        [
            "Ders Kodu Ders Adı T U Kredi AKTS Not",
            "BIL101 Programlamaya Giriş II 3 0 3 5 BA",
            "MAT 102 Matematik 4 0 4 6,5 FF",
        ]);

        Assert.Equal(2, satirlar.Count);
        Assert.Equal(("BIL101", "Programlamaya Giriş II", (decimal?)3, (decimal?)5, HarfNotu.BA), Ayir(satirlar[0]));
        Assert.Equal(("MAT 102", "Matematik", (decimal?)4, (decimal?)6.5m, HarfNotu.FF), Ayir(satirlar[1]));
    }

    [Fact]
    public void BaslikYoksaKrediVeAktsBosKalir()
    {
        var satir = Assert.Single(TranskriptOkuyucu.Ayristir(["3301155 Yabancı Dil 2 2 CC"]));

        Assert.Null(satir.Kredi);
        Assert.Null(satir.Akts);
    }

    [Theory]
    [InlineData("Genel not ortalaması 2,85")]
    [InlineData("BIL101 Programlama 3 5")]
    [InlineData("Öğrenci No 231201001 AA")]
    public void DersSatiriOlmayanAtlanir(string satir) => Assert.Empty(TranskriptOkuyucu.Ayristir([satir]));

    [Fact]
    public void BozukDosyaOneriUretmez() => Assert.Empty(TranskriptOkuyucu.Oku(new MemoryStream("bozuk"u8.ToArray())));

    private static (string, string, decimal?, decimal?, HarfNotu) Ayir(TranskriptSatiri s) =>
        (s.Kod, s.Ad, s.Kredi, s.Akts, s.HarfNotu);
}
