using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.ViewModels;
using Xunit;

namespace Intibak.Tests.Basvuru;

public class OgrenciAnaSayfaVerisiTestleri
{
    [Fact]
    public void BasvuruYoksaGercekBosDurumGosterilir()
    {
        var model = OgrenciAnaSayfaVerisi.Olustur(null);
        Assert.Equal(AnaSayfaDurumu.BasvuruYok, model.Durum);
        Assert.Null(model.Basvuru);
        Assert.Empty(model.Duyurular);
        Assert.All(model.Adimlar, adim => Assert.Equal(AdimDurumu.Bilgi, adim.Durum));
    }

    [Fact]
    public void EksikTaslakBitmisGibiGosterilmez()
    {
        var basvuru = YeniBasvuru(BasvuruDurumu.Taslak);
        var girdi = new GonderimGirdisi(true, true, null, null, [], [], true);

        var model = OgrenciAnaSayfaVerisi.Olustur(basvuru, girdi);

        Assert.Equal(AnaSayfaDurumu.Taslak, model.Durum);
        Assert.Equal(AdimDurumu.Tamamlandi, model.Adimlar[0].Durum);
        Assert.Equal(AdimDurumu.Simdiki, model.Adimlar[1].Durum);
        Assert.Equal(AdimDurumu.Bekliyor, model.Adimlar[3].Durum);
        Assert.Equal("Gönderimde atanacak", model.Basvuru!.Donem);
    }

    [Theory]
    [InlineData(BasvuruDurumu.Yeni)]
    [InlineData(BasvuruDurumu.Inceleniyor)]
    [InlineData(BasvuruDurumu.KararHazir)]
    [InlineData(BasvuruDurumu.UstYaziHazir)]
    [InlineData(BasvuruDurumu.DekanligaGonderildi)]
    public void GonderilenBasvuruOgrenciyeAraKarariGostermez(BasvuruDurumu durum)
    {
        var basvuru = YeniBasvuru(durum);
        basvuru.KararTamamlanmaZamani = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        basvuru.MuafAkts = 75;
        basvuru.KomisyonNotu = "Komisyonun iç notu";
        basvuru.IntibakSinifi = 3;

        var model = OgrenciAnaSayfaVerisi.Olustur(basvuru);

        Assert.Equal(AnaSayfaDurumu.Gonderildi, model.Durum);
        Assert.Empty(model.Duyurular);
        Assert.Equal("M-2026-00001", model.Basvuru!.BasvuruNo);
        Assert.Equal("Gönderim", model.Basvuru.TarihEtiketi);
        Assert.Equal(new DateOnly(2026, 12, 20), model.Basvuru.Tarih);
        Assert.Equal(AdimDurumu.Tamamlandi, model.Adimlar[0].Durum);
        Assert.Equal(AdimDurumu.Simdiki, model.Adimlar[1].Durum);
        Assert.Equal(AdimDurumu.Bekliyor, model.Adimlar[2].Durum);
        Assert.Equal(AdimDurumu.Bekliyor, model.Adimlar[3].Durum);
        Assert.DoesNotContain(model.Adimlar, adim => adim.Aciklama.Contains("muaf oldu", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(model.Adimlar, adim => adim.Aciklama.Contains(basvuru.KomisyonNotu!, StringComparison.Ordinal));
    }

    [Fact]
    public void GonderimTarihiYoksaOlusturmaTarihiGonderimOlarakSunulmaz()
    {
        var basvuru = YeniBasvuru(BasvuruDurumu.Yeni);
        basvuru.GonderilmeZamani = null;

        var model = OgrenciAnaSayfaVerisi.Olustur(basvuru);

        Assert.Equal("Oluşturulma", model.Basvuru!.TarihEtiketi);
        Assert.Equal(new DateOnly(2026, 12, 19), model.Basvuru.Tarih);
    }

    private static MuafiyetBasvurusu YeniBasvuru(BasvuruDurumu durum) => new()
    {
        BasvuruNo = "M-2026-00001",
        OgrenciKullaniciId = "ogrenci-1",
        Durum = durum,
        OlusturulmaZamani = new DateTime(2026, 12, 19, 20, 0, 0, DateTimeKind.Utc),
        GuncellenmeZamani = new DateTime(2026, 12, 19, 21, 0, 0, DateTimeKind.Utc),
        GonderilmeZamani = durum == BasvuruDurumu.Taslak ? null : new DateTime(2026, 12, 19, 22, 0, 0, DateTimeKind.Utc),
    };
}
