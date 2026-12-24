using Intibak.Web.Services;
using Intibak.Web.ViewModels;

namespace Intibak.Tests.Basvuru;

// Öğrenci adına başvurunun veritabanına ulaşmadan dönen denetimleri. Servis bilerek veritabanı ve belge servisi olmadan
// kurulur: bir denetim yanlışlıkla geçerse test NullReferenceException ile düşer.
public class OgrenciAdinaBasvuruOnDenetimTestleri
{
    private static readonly DateOnly Bugun = new(2026, 12, 22);
    private const string TarihSayiHatasi = "Gelen yazının geçerli tarihini ve sayısını girin.";
    private const string SayiSiniriHatasi = "Bir seferde 1–10 öğrenci girin.";
    private const string NumaraHatasi = "Öğrenci numarası 5–12 rakam olmalıdır.";

    private sealed class SabitSaat : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TurkiyeZamani.Dilimi;
    }

    private static async Task<OgrenciAdinaBasvuruSonucu> OlusturAsync(DateOnly? tarih, params string[] nolar)
    {
        var servis = new OgrenciAdinaBasvuruServisi(null!, null!, null!, new SabitSaat(), null!);
        var form = new OgrenciAdinaBasvuruFormu
        {
            Tarih = tarih,
            Sayi = "E-123",
            Ogrenciler = [.. nolar.Select(no => new OgrenciAdinaBasvuruSatiri { OgrenciNo = no })],
        };
        var sonuc = await servis.OlusturAsync(form, new DenetimAktoru("u1", "10001", "Komisyon üyesi"),
            TestContext.Current.CancellationToken);
        Assert.Null(sonuc.DonemId);
        Assert.Empty(sonuc.BasvuruIdleri);
        Assert.NotEmpty(sonuc.Hatalar);
        return sonuc;
    }

    [Fact]
    public async Task YarinkiVeyaBosTarihReddedilir_BugunKabulEdilir()
    {
        Assert.Equal([TarihSayiHatasi], (await OlusturAsync(Bugun.AddDays(1))).Hatalar);
        Assert.Equal([TarihSayiHatasi], (await OlusturAsync(null)).Hatalar);
        // Bugünün tarihi tarih denetiminden geçer; sıradaki denetime (öğrenci sayısı) takılır.
        Assert.Equal([SayiSiniriHatasi], (await OlusturAsync(Bugun)).Hatalar);
    }

    [Fact]
    public async Task OncekiDoneminTarihiReddedilir_GuncelDoneminIlkGunuGecer()
    {
        var onceki = await OlusturAsync(new DateOnly(2026, 7, 31), "231201001");

        Assert.Contains("güncel döneme ait olmalıdır", Assert.Single(onceki.Hatalar));
        Assert.Equal([SayiSiniriHatasi], (await OlusturAsync(new DateOnly(2026, 8, 1))).Hatalar);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task OgrenciSayisiBirIleOnArasindaOlmali(int adet)
    {
        var nolar = Enumerable.Range(1, adet).Select(i => $"2312010{i:00}").ToArray();

        Assert.Equal([SayiSiniriHatasi], (await OlusturAsync(Bugun, nolar)).Hatalar);
    }

    [Theory]
    [InlineData("1234", false)]
    [InlineData("12345", true)]
    [InlineData("123456789012", true)]
    [InlineData("1234567890123", false)]
    public async Task OgrenciNumarasiBesIleOnIkiRakamOlmali(string no, bool numaraGecerli)
    {
        var hatalar = (await OlusturAsync(Bugun, no)).Hatalar; // dosya ve ders yok: başka hatalar her durumda vardır

        Assert.Equal(!numaraGecerli, hatalar.Contains($"1. öğrenci: {NumaraHatasi}"));
    }

    [Fact]
    public async Task AyniNumaraIkiKezGirilemez_BastakiSondakiBoslukSayilmaz()
    {
        var sonuc = await OlusturAsync(Bugun, "231201001", " 231201001 ");

        Assert.Contains("Aynı öğrenci numarası birden fazla kez girilmiş.", sonuc.Hatalar);
    }
}
