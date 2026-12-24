using Intibak.Web.Domain;
using Intibak.Web.Services.Panel;
using Microsoft.Extensions.Options;

namespace Intibak.Tests.Panel;

public sealed class BasvuruSureTakibiTestleri
{
    [Theory]
    [InlineData(4, BasvuruSureDurumu.DevamEdiyor, 5)]
    [InlineData(8, BasvuruSureDurumu.DevamEdiyor, 3)]
    [InlineData(9, BasvuruSureDurumu.Yaklasiyor, 2)]
    [InlineData(10, BasvuruSureDurumu.Yaklasiyor, 1)]
    [InlineData(11, BasvuruSureDurumu.Yaklasiyor, 0)]
    [InlineData(12, BasvuruSureDurumu.Gecikti, 0)]
    public void CumaGelenBasvurudaBesIsGunuVeSonGunDahil(int gun, BasvuruSureDurumu durum, int kalan)
    {
        var sure = Takip(new(2026, 12, gun, 9, 0, 0, TimeSpan.Zero))
            .Hesapla(BasvuruDurumu.Yeni, new(2026, 12, 4), null);

        Assert.Equal(new BasvuruSuresi(new(2026, 12, 11), durum, kalan), sure);
    }

    [Fact]
    public void HaftaSonuGelenBasvuruIlkIsGunundeSayilmayaBaslar()
    {
        var sure = Takip(new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero)).Hesapla(BasvuruDurumu.Yeni, new(2026, 12, 5), null);
        Assert.Equal(new DateOnly(2026, 12, 11), sure?.SonGun);
    }

    [Fact]
    public void YaziTarihiGonderimeOnceliklidirVeYarimGunIsGunuSayilmaz()
    {
        var sure = Takip(new(2026, 11, 4, 9, 0, 0, TimeSpan.Zero))
            .Hesapla(BasvuruDurumu.Inceleniyor, new(2026, 10, 26), new(2026, 11, 3, 10, 0, 0, DateTimeKind.Utc));

        Assert.Equal(new BasvuruSuresi(new(2026, 11, 4), BasvuruSureDurumu.Yaklasiyor, 0), sure);
    }

    [Fact]
    public void GonderimVeBugunTurkiyeTakvimGununeDonusturulur()
    {
        var saat = new DateTimeOffset(2026, 12, 11, 21, 0, 0, TimeSpan.Zero);
        var takip = Takip(saat);
        var sqlGonderimi = new DateTime(2026, 12, 3, 21, 30, 0, DateTimeKind.Unspecified);

        Assert.Equal(new DateOnly(2026, 12, 12), takip.Bugun);
        Assert.Equal(new BasvuruSuresi(new(2026, 12, 11), BasvuruSureDurumu.Gecikti, 0),
            takip.Hesapla(BasvuruDurumu.Yeni, null, sqlGonderimi));
    }

    [Fact]
    public void BayramArifesiVeEkTatilTarihleriDahilTatillerAtlanir()
    {
        var takip = Takip(new(2026, 3, 17, 9, 0, 0, TimeSpan.Zero), new()
        {
            YillikTatilTarihleri = new() { [2026] = [new(2026, 3, 19), new(2026, 3, 20), new(2026, 3, 21), new(2026, 3, 22)] },
            EkTatilTarihleri = [new(2026, 3, 23)],
        });

        Assert.Equal(new DateOnly(2026, 3, 27), takip.Hesapla(BasvuruDurumu.Yeni, new(2026, 3, 17), null)?.SonGun);
    }

    [Fact]
    public void BirdenCokNedenleTatilOlanGunBirKezAtlanir()
    {
        var takip = Takip(new(2027, 5, 14, 9, 0, 0, TimeSpan.Zero), new()
        {
            YillikTatilTarihleri = new() { [2027] = [new(2027, 5, 15), new(2027, 5, 16), new(2027, 5, 17), new(2027, 5, 18), new(2027, 5, 19)] },
        });
        Assert.Equal(new DateOnly(2027, 5, 26), takip.Hesapla(BasvuruDurumu.Yeni, new(2027, 5, 14), null)?.SonGun);
    }

    [Fact]
    public void YilGecisindeYilbasiAtlanirVeDogrulanmamisTakvimdeSonGunUretilmez()
    {
        var saat = new DateTimeOffset(2026, 12, 29, 9, 0, 0, TimeSpan.Zero);
        var gelis = new DateOnly(2026, 12, 29);
        Assert.Equal(new DateOnly(2027, 1, 6), Takip(saat).Hesapla(BasvuruDurumu.Yeni, gelis, null)?.SonGun);
        Assert.Equal(new BasvuruSuresi(null, BasvuruSureDurumu.TakvimEksik),
            Takip(saat, new() { YillikTatilTarihleri = new() { [2026] = [] } }).Hesapla(BasvuruDurumu.Yeni, gelis, null));
    }

    [Theory]
    [InlineData(BasvuruDurumu.KararHazir)]
    [InlineData(BasvuruDurumu.UstYaziHazir)]
    [InlineData(BasvuruDurumu.DekanligaGonderildi)]
    [InlineData(BasvuruDurumu.Taslak)]
    public void KarariHazirOlanBasvuruGecikmezYenidenAcilincaEskiSureSurer(BasvuruDurumu durum)
    {
        var takip = Takip(new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero));
        var gelis = new DateOnly(2026, 12, 4);

        Assert.Null(takip.Hesapla(durum, gelis, null));
        Assert.Equal(new BasvuruSuresi(new(2026, 12, 11), BasvuruSureDurumu.Gecikti, 0),
            takip.Hesapla(BasvuruDurumu.Inceleniyor, gelis, null));
    }

    [Fact]
    public void EksikVeyaGelecektekiGelisTarihineSonGunUretilmez()
    {
        var takip = Takip(new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
        var beklenen = new BasvuruSuresi(null, BasvuruSureDurumu.GelisTarihiBelirsiz);

        Assert.Equal(beklenen, takip.Hesapla(BasvuruDurumu.Yeni, null, null));
        Assert.Equal(beklenen, takip.Hesapla(BasvuruDurumu.Yeni, new(2026, 12, 5), null));
    }

    private static BasvuruSureTakibi Takip(DateTimeOffset utc, IsGunuTakvimiAyarlari? ayarlar = null) =>
        new(new SabitSaat(utc), Options.Create(ayarlar ?? new() { YillikTatilTarihleri = new() { [2026] = [], [2027] = [] } }));

    private sealed class SabitSaat(DateTimeOffset utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utc;
    }
}
