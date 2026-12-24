using Intibak.Web.Services.Ciktilar;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Intibak.Tests.Panel;

public class UstYaziPdfTestleri
{
    [Fact]
    public void OzelSablonDegiskenleriniTekGecisteDoldururVePdfyeYazar()
    {
        var ayarlar = new BelgeAyarlariIcerigi(new("Özel başlık {YAZI_TARIHI}",
            "{TOPLANTI_TARIHI} {TOPLANTI_SAATI} {GECIS_TURU} {DONEM}\n{GELEN_YAZILAR}",
            "{KOMISYON_BASKANI}", "Ek: {EK_SAYISI} karar, {OGRENCI_SAYISI} öğrenci"),
            [new("Doç. Dr.", "Örnek Başkan", true, "baskan@example.test")]);
        YaziIlgisi[] ilgiler = [new("E-{EK_SAYISI}", new(2026, 12, 9))];
        var sonuc = UstYaziPdf.MetniOlustur(ayarlar, ilgiler, "Güz", new(2026, 12, 15),
            new(2026, 12, 14), new(9, 30), "DGS", 1);
        Assert.Equal("Özel başlık 15.12.2026", sonuc.Baslik);
        Assert.Contains("14.12.2026 09:30 DGS Güz", sonuc.Govde);
        Assert.Contains("E-{EK_SAYISI}", sonuc.Govde);
        Assert.Equal("Doç. Dr. Örnek Başkan\nKomisyon Başkanı", sonuc.Imza);
        Assert.Equal("Ek: 1 karar, 1 öğrenci", sonuc.Ekler);

        using var pdf = PdfDocument.Open(UstYaziPdf.Olustur(12, ilgiler, "Güz", new(2026, 12, 15),
            new(2026, 12, 14), new(9, 30), "DGS", [new("B-1", "000001", "Örnek Öğrenci", 30, 2, 3)], ayarlar));
        var metin = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        Assert.Contains(sonuc.Baslik, metin);
        Assert.Contains("Doç. Dr. Örnek Başkan", metin);
        Assert.Contains(sonuc.Ekler, metin);
        Assert.DoesNotContain("baskan@example.test", metin);
    }

    [Fact]
    public void CokSayfaliUstYaziIlgiyiVeOgrenciKararOzetiniYazar()
    {
        var ogrenciler = Enumerable.Range(1, 90).Select(i => new UstYaziOgrencisi(
            $"B-{i:000}", $"{i:000000}", i == 90 ? "Çağla Şahin" : $"Öğrenci {i}",
            32.5m, 2, 3)).ToArray();

        YaziIlgisi[] ilgiler =
        [
            new("E-100-42", new DateOnly(2026, 12, 9)),
            new("E-100-43", new DateOnly(2026, 12, 10)),
        ];
        var cikti = UstYaziPdf.Olustur(12, ilgiler, "2026–2027 Güz", new DateOnly(2026, 12, 15),
            new DateOnly(2026, 12, 14), new TimeOnly(9, 30), "DGS, Yatay Geçiş", ogrenciler);

        using var pdf = PdfDocument.Open(cikti);
        Assert.True(pdf.NumberOfPages > 1);
        var sayfalar = pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)).ToArray();
        Assert.Contains("TEKNOLOJİ FAKÜLTESİ DEKANLIĞINA", sayfalar[0]);
        Assert.Contains("09.12.2026 tarihli ve E-100-42 sayılı yazınız.", sayfalar[0]);
        Assert.Contains("10.12.2026 tarihli ve E-100-43 sayılı yazınız.", sayfalar[0]);
        Assert.Contains("2026–2027 Güz", sayfalar[0]);
        Assert.Contains("14.12.2026 – 09:30", sayfalar[0]);
        Assert.Contains("DGS, Yatay Geçiş", sayfalar[0]);
        Assert.Contains("Kurum içi kayıt numarası: 12", sayfalar[0]);
        Assert.Contains("15.12.2026", sayfalar[0]);
        Assert.Contains("000001", sayfalar[0]);
        Assert.Contains("32,5", sayfalar[0]);
        Assert.Contains("B-090", sayfalar[^1]);
        Assert.Contains("Çağla Şahin", sayfalar[^1]);
        Assert.Contains("90 komisyon kararı", sayfalar[^1]);
        Assert.All(sayfalar, metin => Assert.Contains("Öğrenci No", metin));
    }

    // PDFsharp eşzamanlı çizimde sözcükleri seyrek olarak yanlış konuma yazıyordu (paylaşılan yazı tipi durumu).
    [Fact]
    public void AyniAndaUretilenUstYazilarBozulmaz()
    {
        var ogrenciler = Enumerable.Range(1, 90).Select(i => new UstYaziOgrencisi(
            $"B-{i:000}", $"{i:000000}", $"Öğrenci {i}", 32.5m, 2, 3)).ToArray();
        string IlkSayfa()
        {
            using var pdf = PdfDocument.Open(UstYaziPdf.Olustur(12, [new("E-100-42", new DateOnly(2026, 12, 9))],
                "2026–2027 Güz", new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 14), new TimeOnly(9, 30),
                "DGS, Yatay Geçiş", ogrenciler));
            return ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        }

        string beklenen = IlkSayfa();
        var sonuclar = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, 320, new ParallelOptions { MaxDegreeOfParallelism = 8 }, _ => sonuclar.Add(IlkSayfa()));

        Assert.All(sonuclar, metin => Assert.Equal(beklenen, metin));
    }
}
