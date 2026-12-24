using Intibak.Web.Services;
using Intibak.Web.Services.Ciktilar;
using Intibak.Web.ViewModels;

namespace Intibak.Tests.Panel;

public class TurkiyeZamaniTestleri
{
    // Sunucu hangi saat diliminde olursa olsun sonuç aynı olmalı: testler makine saatine bağlı değil.
    [Theory]
    [InlineData("2026-12-03 22:30:00", DateTimeKind.Unspecified, "04.12.2026")] // 01:30 ertesi gün
    [InlineData("2026-12-03 22:30:00", DateTimeKind.Utc, "04.12.2026")]
    [InlineData("2026-12-03 20:59:59", DateTimeKind.Unspecified, "03.12.2026")] // 23:59:59
    [InlineData("2026-12-03 21:00:00", DateTimeKind.Unspecified, "04.12.2026")] // 00:00:00
    [InlineData("2026-06-30 21:00:00", DateTimeKind.Unspecified, "01.07.2026")]
    public void TarihUtcZamaniTurkiyeGunuyleYazar(string utc, DateTimeKind tur, string beklenen)
    {
        var zaman = DateTime.SpecifyKind(DateTime.Parse(utc, System.Globalization.CultureInfo.InvariantCulture), tur);

        Assert.Equal(beklenen, TurkiyeZamani.Tarih(zaman));
        Assert.Equal(DateOnly.ParseExact(beklenen, "dd.MM.yyyy"), TurkiyeZamani.Gun(zaman));
    }

    [Fact]
    public void YerelKindliZamanOnceUtcyeCevrilir()
    {
        var utc = new DateTime(2026, 12, 3, 22, 30, 0, DateTimeKind.Utc);

        Assert.Equal(TurkiyeZamani.Yerel(utc), TurkiyeZamani.Yerel(utc.ToLocalTime()));
    }

    [Fact]
    public void SaatSaglayiciYerelSaatiTurkiyedenAlir()
    {
        var saglayici = new TurkiyeSaatiSaglayici();

        Assert.Equal(TurkiyeZamani.Dilimi, saglayici.LocalTimeZone);
        var bugun = DateOnly.FromDateTime(saglayici.GetLocalNow().DateTime);
        Assert.Equal(TurkiyeZamani.Gun(saglayici.GetUtcNow().UtcDateTime), bugun);
    }

    [Fact]
    public void CsvGonderimTarihiniTurkiyeGunuyleYazar()
    {
        var liste = CsvListesi(new DateTime(2026, 12, 3, 22, 30, 0, DateTimeKind.Unspecified));

        var csv = System.Text.Encoding.UTF8.GetString(BasvuruListesiCsv.Olustur(liste));

        Assert.Contains("\"04.12.2026\"", csv);
    }

    [Fact]
    public void CsvGonderilmemisBasvuruTarihiniBosBirakir()
    {
        var csv = System.Text.Encoding.UTF8.GetString(BasvuruListesiCsv.Olustur(CsvListesi(null)));

        Assert.Contains("\"Örnek Üniversitesi\";\"\";\"Gönderildi\"", csv);
    }

    private static BasvuruListesiViewModel CsvListesi(DateTime? gonderilme) =>
        new(1, "Güz", 1, [new(1, "M-1", "00123", "Ayşe Yılmaz", "Örnek Üniversitesi", gonderilme, "Gönderildi", "")],
            null, null, []);
}
