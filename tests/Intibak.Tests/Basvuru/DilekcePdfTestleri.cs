using System.Text.RegularExpressions;
using Intibak.Web.Domain;
using Intibak.Web.Services.Ciktilar;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Intibak.Tests.Basvuru;

public sealed class DilekcePdfTestleri
{
    [Fact]
    public void ResmiFormVeSecilenDerslerIlkBasvuruOlarakYazilir()
    {
        var veri = Ornek() with { GonderimTarihi = new DateOnly(2027, 1, 1) };
        using var pdf = PdfDocument.Open(MuafiyetDilekcesiPdf.Olustur(veri));
        Assert.Equal(2, pdf.NumberOfPages);
        var form = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        var ek = ContentOrderTextExtractor.GetText(pdf.GetPage(2));
        Assert.Contains("TEKNOLOJİ FAKÜLTESİ DEKANLIĞINA", form);
        Assert.Contains("TF-ÖİŞL-03", form);
        Assert.Contains("03.08.2026", form);
        Assert.Contains("01.01.2027", form);
        Assert.Contains("Çağla Şahin", form);
        Assert.Contains("Bilgisayar Mühendisliği", form);
        Assert.Contains("T.C. KİMLİK NO", form);
        Assert.Contains("Öğrencinin İmzası", form);
        Assert.Contains("Normal şartlarda, yatay geçişi kabul edilen öğrencinin intibak için", form);
        Assert.DoesNotContain("TASLAK ÖNİZLEME", form);
        Assert.DoesNotMatch(@"(?<!\d)\d{11}(?!\d)", form);
        Assert.Equal(3, Regex.Matches(form, @"\[X\]").Count); // normal öğretim, DGS, ilk başvuru
        Assert.Contains("Yalnızca seçtiğim derslerden muafiyet istiyorum.", ek);
        Assert.Contains("Diğer derslerden muafiyet istenmeme gerekçesi: Çizelge çakışması.", ek);
        Assert.Contains("BİL101 - Gömülü Sistemler / AKTS: 5,5", ek);
        Assert.Contains("BİL102 - Veri Yapıları / AKTS: Belirtilmedi", ek);
    }

    [Fact]
    public void TaslakVeUzunAlanlarEkSayfalardaKirilir()
    {
        var uzun = Ornek() with
        {
            GeldigiUniversite = string.Join(" ", Enumerable.Repeat("Üniversite", 16)) + " Üniversite SON",
            GeldigiFakulteProgram = new string('Ş', 190) + "SON",
            Gerekce = string.Join(" ", Enumerable.Repeat("Öğrencinin Türkçe açıklaması", 33)) + " GEREKÇE SON",
            Dersler = Enumerable.Range(1, 90).Select(i => new DilekceDersi($"D-{i:000}", "İşlemci Mimarisi ve Gömülü Sistemler " + i, 5)).ToList(),
        };
        using var pdf = PdfDocument.Open(MuafiyetDilekcesiPdf.Olustur(uzun));
        Assert.True(pdf.NumberOfPages > 2);
        var form = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        var ekler = pdf.GetPages().Skip(1).Select(p => ContentOrderTextExtractor.GetText(p)).ToArray();
        Assert.Contains("TASLAK ÖNİZLEME", form);
        Assert.Contains("Dilekçe ekindedir.", form);
        Assert.All(ekler, s => Assert.Contains("TASLAK ÖNİZLEME", s));
        var tumEkler = string.Join('\n', ekler);
        Assert.Contains("Üniversite SON", tumEkler);
        Assert.Contains("GEREKÇE SON", tumEkler);
        Assert.Contains("D-090", ekler[^1]);
        Assert.Contains(new string('Ş', 190) + "SON", Regex.Replace(tumEkler, "\\s+", ""));
    }

    public static DilekceVerisi Ornek() => new("M-2026-00001", "Çağla Şahin", "000123456", "5551234567", GirisTuru.DikeyGecis,
        2026, OgretimTuru.Normal, "İstanbul Üniversitesi", "Mühendislik Fakültesi / Bilgisayar Mühendisliği",
        MuafiyetTalebiTuru.SecilenDersler, "Çizelge çakışması.",
        [new("BİL101", "Gömülü Sistemler", 5.5m), new("BİL102", "Veri Yapıları", null)], null);
}
