using System.Text;
using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Intibak.Tests.YazOkulu;

/// <summary>Maskeli ve maskesiz sonuç listesi, maskeleme ve sonuç e-postası (Md. 20; kabul testi 9). Öğrenciler sentetiktir.</summary>
public class SonucListesiTestleri
{
    private static SonucKaydi Kayit(string no = "231201001", string ad = "Şule İnce", string karsiDers = "Karşı Ders") =>
        new(no, ad, "SNT001", "Sentetik Ders", "Sentetik Üniversitesi", "KRS1", karsiDers, YazOkuluGorusu.UygunDegil);

    [Theory]
    [InlineData("231201001", "23*****01")]
    [InlineData("123456", "12**56")]
    [InlineData("12345", "*****")]
    [InlineData("1", "***")]
    [InlineData("", "***")]
    [InlineData(null, "***")]
    public void NumaraMaskesi(string? no, string beklenen) => Assert.Equal(beklenen, ListeMaskeleme.Numara(no));

    [Theory]
    [InlineData("Şule İnce Ak", "Ş** İ** A**")]
    [InlineData("  Ğ   Öz ", "Ğ** Ö**")]
    [InlineData("Işıl", "I**")]
    [InlineData("", "**")]
    [InlineData(null, "**")]
    public void AdMaskesi(string? ad, string beklenen) => Assert.Equal(beklenen, ListeMaskeleme.AdSoyad(ad));

    [Fact]
    public void MaskeliListedeTamNumaraVeAdYokturNotVardir()
    {
        var liste = SonucListesi.Olustur(2027, [Kayit()], maskeli: true);
        foreach (var metin in new[] { CsvMetni(liste), PdfMetni(liste) })
        {
            Assert.DoesNotContain("231201001", metin);
            Assert.DoesNotContain("Şule", metin);
            Assert.DoesNotContain("İnce", metin);
            Assert.Contains("23*****01", metin);
            Assert.Contains("ön değerlendirme niteliğindedir", metin);
            Assert.Contains("Uygun değil", metin);
        }
    }

    [Fact]
    public void MaskesizListedeTamBilgiVardirOnDegerlendirmeNotuYoktur()
    {
        var liste = SonucListesi.Olustur(2027, [Kayit()], maskeli: false);
        foreach (var metin in new[] { CsvMetni(liste), PdfMetni(liste) })
        {
            Assert.Contains("231201001", metin);
            Assert.Contains("Şule", metin);
            Assert.DoesNotContain("ön değerlendirme niteliğindedir", metin);
        }
    }

    [Fact]
    public void MaskeliListeNumaraSirasiniSizdirmaz()
    {
        // Yalnızca gizlenen haneleri farklı iki öğrenci: sıra, kayıtların geliş sırasında kalır.
        SonucKaydi[] kayitlar = [Kayit("239999901", "Zeynep Sentetik"), Kayit("230000001", "Ali Sentetik")];
        Assert.Equal(["Z** S**", "A** S**"], SonucListesi.Olustur(2027, kayitlar, true).Satirlar.Select(s => s[1]));
        Assert.Equal(["230000001", "239999901"], SonucListesi.Olustur(2027, kayitlar, false).Satirlar.Select(s => s[0]));
    }

    [Fact]
    public void CsvFormulCalistirmazVeSatirBolmez()
    {
        var csv = CsvMetni(SonucListesi.Olustur(2027, [Kayit(ad: "=HYPERLINK(\"x\")", karsiDers: "Ders\r\n\"A\";B")], maskeli: false));
        var satirlar = csv.Split("\r\n");
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", satirlar[1]);
        Assert.Contains("\"KRS1 Ders  \"\"A\"\";B\"", satirlar[1]);
        Assert.Equal("", satirlar[2]);
    }

    [Fact]
    public void CokSayfaliPdfA4turSatirKaybetmezVeSayfaNumarasiTasir()
    {
        var kayitlar = Enumerable.Range(1, 120).Select(i => Kayit($"23{i:0000000}", $"Öğrenci {i}")).ToList();
        var liste = SonucListesi.Olustur(2027, kayitlar, maskeli: false);
        using var pdf = PdfDocument.Open(liste.Pdf());
        Assert.True(pdf.NumberOfPages > 1);
        var sayfalar = pdf.GetPages().ToList();
        Assert.All(sayfalar, s => Assert.Equal((595, 842), ((int)Math.Round(s.Width), (int)Math.Round(s.Height))));
        var metinler = sayfalar.Select(s => ContentOrderTextExtractor.GetText(s)).ToList();
        for (var i = 0; i < metinler.Count; i++) Assert.Contains($"Sayfa {i + 1} / {metinler.Count}", metinler[i]);
        var tumu = string.Concat(metinler);
        Assert.All(kayitlar, k => Assert.Contains(k.OgrenciNo, tumu));
        Assert.Equal(120, liste.Satirlar.Count);
        Assert.Equal(120, CsvMetni(liste).Split("\r\n").Count(s => s.StartsWith("\"23", StringComparison.Ordinal)));
    }

    [Fact]
    public void DosyaAdiVeTuruBicimeGoredir()
    {
        var csv = YazOkuluSonucListesiServisi.Dosya(2027, SonucListesi.Olustur(2027, [Kayit()], true), ListeBicimi.Csv);
        Assert.Equal(("yaz-okulu-2027-maskeli.csv", "text/csv; charset=utf-8"), (csv.DosyaAdi, csv.IcerikTuru));
        var pdf = YazOkuluSonucListesiServisi.Dosya(2027, SonucListesi.Olustur(2027, [Kayit()], false), ListeBicimi.Pdf);
        Assert.Equal(("yaz-okulu-2027-ogrenci-isleri.pdf", "application/pdf"), (pdf.DosyaAdi, pdf.IcerikTuru));
    }

    [Fact]
    public void EpostaYalnizcaKendiDersleriniIcerirVeKesinSonucSoylemez()
    {
        var metin = SonucEpostasi.Metin(2027, "Sentetik Öğrenci",
        [
            new("SNT001", "Ders A", "Sentetik Üniversitesi", "Karşı A", YazOkuluGorusu.UygunDegil, "Kredi düşük"),
            new("SNT002", "Ders B", "Sentetik Üniversitesi", "Karşı B", YazOkuluGorusu.Uygun, null),
        ]);
        Assert.Contains("Sayın Sentetik Öğrenci", metin);
        Assert.Contains("Gerekçe: Kredi düşük", metin);
        Assert.Contains("SNT002", metin);
        Assert.Contains(YazOkuluMetinleri.OnDegerlendirmeNotu, metin);
        Assert.Contains("CC altındaki", metin);
        Assert.DoesNotContain("kesin", metin, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onaylan", metin, StringComparison.OrdinalIgnoreCase);
    }

    private static string CsvMetni(SonucListesi liste)
    {
        var bayt = liste.Csv();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bayt[..3]);
        return Encoding.UTF8.GetString(bayt[3..]);
    }

    private static string PdfMetni(SonucListesi liste)
    {
        using var pdf = PdfDocument.Open(liste.Pdf());
        return string.Join(' ', string.Join('\n', pdf.GetPages().Select(s => ContentOrderTextExtractor.GetText(s))).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
