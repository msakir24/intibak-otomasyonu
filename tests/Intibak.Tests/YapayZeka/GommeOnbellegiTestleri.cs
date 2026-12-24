using Intibak.Web.Services.YapayZeka;

namespace Intibak.Tests.YapayZeka;

public sealed class GommeOnbellegiTestleri : IDisposable
{
    private readonly string _klasor = Directory.CreateTempSubdirectory("intibak-gomme-").FullName;

    private string Dosya => Path.Combine(_klasor, "gommeler.bin");

    public void Dispose() => Directory.Delete(_klasor, recursive: true);

    [Fact]
    public void YenidenAcilincaHesaplanmisMetinModeleGitmez()
    {
        var ilk = new GommeOnbellegi(Dosya);
        ilk.GetirVeyaHesapla("Diziler", _ => [0.25f, -0.5f]);
        ilk.Kaydet();

        var vektor = new GommeOnbellegi(Dosya).GetirVeyaHesapla("Diziler", _ => throw new InvalidOperationException());

        Assert.Equal([0.25f, -0.5f], vektor!);
        Assert.Equal(Dosya, Assert.Single(Directory.GetFiles(_klasor)));
    }

    [Fact]
    public void DegisenMetinYenidenHesaplanir()
    {
        var ilk = new GommeOnbellegi(Dosya);
        ilk.GetirVeyaHesapla("Diziler", _ => [1f]);
        ilk.Kaydet();

        Assert.Equal([2f], new GommeOnbellegi(Dosya).GetirVeyaHesapla("Diziler ve listeler", _ => [2f])!);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 })]
    [InlineData(new byte[] { 0x49, 0x47, 0x42, 0x31, 5, 0, 0, 0, 4, 0, 0, 0 })]
    public void BozukDosyaYokSayilirVeYenilenir(byte[] icerik)
    {
        File.WriteAllBytes(Dosya, icerik);
        var onbellek = new GommeOnbellegi(Dosya);

        Assert.Equal([3f], onbellek.GetirVeyaHesapla("Ağaçlar", _ => [3f])!);
        onbellek.Kaydet();
        Assert.Equal([3f], new GommeOnbellegi(Dosya).GetirVeyaHesapla("Ağaçlar", _ => null)!);
    }

    [Fact]
    public void YazilamayanKlasorAkisiBozmaz()
    {
        var onbellek = new GommeOnbellegi(Path.Combine(_klasor, "yok", "gommeler.bin"));

        Assert.Equal([1f], onbellek.GetirVeyaHesapla("Grafikler", _ => [1f])!);
        onbellek.Kaydet();
        Assert.Equal([1f], onbellek.GetirVeyaHesapla("Grafikler", _ => null)!);
    }

    [Fact]
    public async Task YapistirilanMetinDosyayaYazilmaz()
    {
        var gomucu = new YolluGomucu(Dosya);
        var dersler = new[] { new OneriDersi(1, "Fizik", null), new OneriDersi(2, "Kimya", null) };

        await new IcerikKarsilastirmaServisi(gomucu).EnYakinlarAsync("Karşı ders", null, dersler, TestContext.Current.CancellationToken);
        Assert.Equal(3, gomucu.Sayac);

        // Yeniden başlatma: iki bölüm dersi dosyadan gelir, karşı ders yeniden hesaplanır.
        await new IcerikKarsilastirmaServisi(gomucu).EnYakinlarAsync("Karşı ders", null, dersler, TestContext.Current.CancellationToken);
        Assert.Equal(4, gomucu.Sayac);
    }

    private sealed class YolluGomucu(string yol) : IMetinGomucu
    {
        public int Sayac { get; private set; }

        public string? OnbellekDosyasi => yol;

        public float[]? Gom(string metin)
        {
            Sayac++;
            return [metin.Length, 1f];
        }
    }
}
