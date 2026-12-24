using Intibak.Web.Services.Obis;

namespace Intibak.Tests.Obis;

/// <summary>Headbar GANO kararları. Gerçek ÖBİS yoktur; yalnızca sentetik sahte kaynaklar kullanılır, ağa/veritabanına gidilmez.</summary>
public class GanoGosterimiTestleri
{
    private static readonly DateTime An = new(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc);

    private sealed class SabitKaynak(GanoSonucu sonuc) : IOgrenciBilgiKaynagi
    {
        public int CagriSayisi { get; private set; }

        public Task<GanoSonucu> GanoGetirAsync(string ogrenciNo, CancellationToken iptal = default)
        {
            CagriSayisi++;
            return Task.FromResult(sonuc);
        }
    }

    private sealed class HataVerenKaynak : IOgrenciBilgiKaynagi
    {
        public Task<GanoSonucu> GanoGetirAsync(string ogrenciNo, CancellationToken iptal = default) =>
            throw new HttpRequestException("sentetik kaynak hatası");
    }

    private sealed class TakilanKaynak : IOgrenciBilgiKaynagi
    {
        public async Task<GanoSonucu> GanoGetirAsync(string ogrenciNo, CancellationToken iptal = default)
        {
            await Task.Delay(Timeout.Infinite, iptal);
            return GanoSonucu.KaynakYok;
        }
    }

    [Fact]
    public async Task KapaliKaynakKaynakYapilandirilmadiDerVeGosterimYoktur()
    {
        var sonuc = await new KapaliOgrenciBilgiKaynagi().GanoGetirAsync("999900001", TestContext.Current.CancellationToken);

        Assert.Equal(GanoDurumu.KaynakYapilandirilmadi, sonuc.Durum);
        Assert.Null(sonuc.Gano);
        Assert.Null(sonuc.KaynakAdi);
        Assert.Null(sonuc.CekilmeZamaniUtc);

        var gosterim = await GanoGosterimiHazirlayici.HazirlaAsync(
            new KapaliOgrenciBilgiKaynagi(), "999900001", TestContext.Current.CancellationToken);
        Assert.Null(gosterim);
    }

    [Fact]
    public async Task KaynakKayitliDegilseGosterimYoktur()
    {
        Assert.Null(await GanoGosterimiHazirlayici.HazirlaAsync(null, "999900001", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("3.12", "3,12")]
    [InlineData("0", "0,00")]
    [InlineData("4", "4,00")]
    [InlineData("2.5", "2,50")]
    [InlineData("3.126", "3,13")]
    public void GecerliDegerTurkceBicimdeKaynakAdiylaGosterilir(string gano, string beklenen)
    {
        var gosterim = GanoGosterimiHazirlayici.Bicimle(
            GanoSonucu.Deger(decimal.Parse(gano, System.Globalization.CultureInfo.InvariantCulture), "ÖBİS", An));

        Assert.NotNull(gosterim);
        Assert.Equal(beklenen, gosterim.Deger);
        Assert.Equal("ÖBİS", gosterim.Kaynak);
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("-1")]
    [InlineData("4.01")]
    [InlineData("100")]
    public void AralikDisiDegerGosterilmez(string gano)
    {
        var sonuc = GanoSonucu.Deger(decimal.Parse(gano, System.Globalization.CultureInfo.InvariantCulture), "ÖBİS", An);
        Assert.Null(GanoGosterimiHazirlayici.Bicimle(sonuc));
    }

    [Fact]
    public void DegerYoksaVeyaDurumAlindiDegilseGosterilmez()
    {
        Assert.Null(GanoGosterimiHazirlayici.Bicimle(null));
        Assert.Null(GanoGosterimiHazirlayici.Bicimle(GanoSonucu.KaynakYok));
        Assert.Null(GanoGosterimiHazirlayici.Bicimle(GanoSonucu.DegerYok("ÖBİS", An)));
        // Durum "alındı" ama değer boş: tutarsız kaynak yanıtı gösterilmez.
        Assert.Null(GanoGosterimiHazirlayici.Bicimle(new GanoSonucu(GanoDurumu.Alindi, null, "ÖBİS", An)));
        // Durum "yok" iken değer gelse bile gösterilmez.
        Assert.Null(GanoGosterimiHazirlayici.Bicimle(new GanoSonucu(GanoDurumu.Yok, 3.12m, "ÖBİS", An)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void KaynakAdiOlmayanDegerGosterilmez(string? kaynakAdi)
    {
        Assert.Null(GanoGosterimiHazirlayici.Bicimle(new GanoSonucu(GanoDurumu.Alindi, 3.12m, kaynakAdi, An)));
    }

    [Fact]
    public async Task KaynakDegerVerirseGosterimOlusur()
    {
        var kaynak = new SabitKaynak(GanoSonucu.Deger(3.12m, "ÖBİS", An));

        var gosterim = await GanoGosterimiHazirlayici.HazirlaAsync(kaynak, "999900001", TestContext.Current.CancellationToken);

        Assert.Equal(new GanoGosterimi("3,12", "ÖBİS"), gosterim);
        Assert.Equal(1, kaynak.CagriSayisi);
    }

    [Fact]
    public async Task KaynakHatasiGosterimiDusurmezGosterimYoktur()
    {
        var gosterim = await GanoGosterimiHazirlayici.HazirlaAsync(
            new HataVerenKaynak(), "999900001", TestContext.Current.CancellationToken);
        Assert.Null(gosterim);
    }

    [Fact]
    public async Task ZamanAsimiGosterimYokSayilir()
    {
        var gosterim = await GanoGosterimiHazirlayici.HazirlaAsync(
            new TakilanKaynak(), "999900001", TestContext.Current.CancellationToken, TimeSpan.FromMilliseconds(50));
        Assert.Null(gosterim);
    }

    [Fact]
    public async Task IstekIptalEdilirseIptalDisariCikar()
    {
        using var iptal = new CancellationTokenSource();
        await iptal.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            GanoGosterimiHazirlayici.HazirlaAsync(new TakilanKaynak(), "999900001", iptal.Token));
    }
}
