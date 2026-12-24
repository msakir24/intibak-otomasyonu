using ClosedXML.Excel;
using System.Text.Json;
using Intibak.Web.Domain;
using Intibak.Web.Services.Ciktilar;
using Intibak.Web.Services.Panel;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Intibak.Tests.Panel;

public class KomisyonKarariTestleri
{
    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public void IkiBicimDeKarardakiImzaSatirlariniKullanirVeEskiKararlarImzasizKalir(DateTimeKind zamanTuru)
    {
        var basvuru = new MuafiyetBasvurusu
        {
            BasvuruNo = "B-123", OgrenciKullaniciId = "1",
            Ogrenci = new Kullanici { AdSoyad = "Örnek Öğrenci", UserName = "0001" },
            Durum = BasvuruDurumu.KararHazir, MuafAkts = 30, IntibakSinifi = 2,
            KararTamamlanmaZamani = new DateTime(2026, 12, 31, 21, 15, 0, zamanTuru),
            KararImzalari = JsonSerializer.Serialize(new KomisyonImzasi[]
            {
                new("Dr.", "Örnek Üye", false, "uye@example.test"),
                new("Prof. Dr.", "Örnek Başkan", true, "baskan@example.test"),
            }),
        };
        var bilgi = BasvuruPaneliGorunumu.Ayrinti(basvuru, null);
        var karar = new KomisyonKarari(basvuru, bilgi);
        using var pdf = PdfDocument.Open(karar.Pdf());
        var pdfMetni = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        using var kitap = new XLWorkbook(new MemoryStream(karar.Excel()));
        var excelMetni = string.Join('\n', kitap.Worksheet(1).CellsUsed().Select(h => h.GetString()));
        foreach (var metin in new[] { pdfMetni, excelMetni })
        {
            Assert.Contains("Prof. Dr. Örnek Başkan · Komisyon Başkanı", metin);
            Assert.Contains("Dr. Örnek Üye · Komisyon Üyesi", metin);
            Assert.DoesNotContain("example.test", metin);
            Assert.Contains("01.01.2027 00:15", metin);
        }

        basvuru.KararImzalari = null;
        var eski = new KomisyonKarari(basvuru, bilgi);
        using var eskiPdf = PdfDocument.Open(eski.Pdf());
        Assert.DoesNotContain("İmza:", ContentOrderTextExtractor.GetText(eskiPdf.GetPage(1)));
        using var eskiKitap = new XLWorkbook(new MemoryStream(eski.Excel()));
        Assert.DoesNotContain(eskiKitap.Worksheet(1).CellsUsed(), h => h.GetString().Contains("İmza:"));
    }

    [Fact]
    public void CokSayfaliKararKaynakHedefNotVeKredileriKorur()
    {
        var b = new MuafiyetBasvurusu
        {
            BasvuruNo = "B-123", OgrenciKullaniciId = "1",
            Ogrenci = new Kullanici { AdSoyad = "Çağla Şahin", UserName = "0001" },
            Durum = BasvuruDurumu.KararHazir, MuafAkts = 60, IntibakSinifi = 2,
            KararTamamlanmaZamani = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc),
            KomisyonNotu = "Komisyon görüşü\n=2+3",
        };
        for (int i = 1; i <= 30; i++)
        {
            var kaynak = new TranskriptDersi
            {
                Kod = $"{i:0000}", Ad = "=1+2", Kredi = 1.5m, HarfNotu = HarfNotu.NotsuzBasarili,
            };
            var hedef = new Ders { Kod = $"BLM{i}", Ad = "İşletim Sistemleri", Akts = 2, Kredi = 2 };
            b.Eslestirmeler.Add(new Eslestirme
            {
                Sira = i, Karar = MuafiyetKarari.M,
                Kaynaklar = [new() { TranskriptDersi = kaynak }],
                Hedefler = [new() { Ders = hedef }],
            });
        }

        var karar = new KomisyonKarari(b, BasvuruPaneliGorunumu.Ayrinti(b, null));
        using var pdf = PdfDocument.Open(karar.Pdf());
        Assert.True(pdf.NumberOfPages > 1);
        var metin = string.Join(" ", pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)));
        Assert.Contains("BLM30", metin);
        Assert.Contains("ortalamaya katılmaz", metin);
        Assert.Contains("Komisyon notu: Komisyon görüşü", metin); // Md. 14 ve B6 kararı 9: not karara yazdırılır

        using var akis = new MemoryStream(karar.Excel());
        using var kitap = new XLWorkbook(akis);
        var sayfa = kitap.Worksheet(1);
        var satir = sayfa.RowsUsed().First(r => r.Cell(2).GetString() == "Kaynak");
        Assert.Equal("0001", satir.Cell(3).GetString());
        Assert.False(satir.Cell(4).HasFormula);
        Assert.Equal("=1+2", satir.Cell(4).GetString());
        Assert.Equal(1.5, satir.Cell(5).GetDouble());
        Assert.Equal("M", satir.Cell(8).GetString());
        Assert.Equal(30, sayfa.RowsUsed().Count(r => r.Cell(2).GetString() == "Hedef"));
        Assert.Contains(sayfa.CellsUsed(), c => c.GetString() == "Komisyon notu: Komisyon görüşü");
        var ikinciSatir = Assert.Single(sayfa.CellsUsed(), c => c.GetString() == "=2+3");
        Assert.False(ikinciSatir.HasFormula);
        Assert.Single(kitap.Worksheets); // müfredat dersi yoksa müfredat tablosu da yok
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  \n ")]
    public void BosNotIcinSatirYazilmaz(string? not)
    {
        var b = Karar();
        b.KomisyonNotu = not;
        var (pdf, _, kitap) = Uret(b);
        using (kitap)
        {
            Assert.DoesNotContain("Komisyon notu", pdf);
            Assert.DoesNotContain(kitap.Worksheet(1).CellsUsed(), c => c.GetString().Contains("Komisyon notu"));
        }
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\r\n")]
    public void UzunNotSayfalaraBolunurVeEksilmez(string ayirici)
    {
        var b = Karar();
        var sozcukler = Enumerable.Range(1, 330).Select(i => $"s{i:000}").ToArray();
        b.KomisyonNotu = string.Join(ayirici, sozcukler);
        if (ayirici == " ") b.KomisyonNotu = b.KomisyonNotu.PadRight(2000, 'x');
        var (pdf, sayfaSayisi, kitap) = Uret(b);
        using (kitap)
        {
            var excel = string.Join(' ', kitap.Worksheet(1).CellsUsed().Select(c => c.GetString()));
            Assert.All(sozcukler, s => { Assert.Contains(s, pdf); Assert.Contains(s, excel); });
            if (ayirici != " ") Assert.True(sayfaSayisi > 2);
            Assert.All(kitap.Worksheet(1).RowsUsed(), r => Assert.InRange(r.Height, 1, 409));
        }
    }

    [Fact]
    public void ButunZorunluDerslerYariyilSirasiylaYazilir_SecmelidenYalnizcaMuafOlan()
    {
        var b = Karar();
        b.KomisyonNotu = null;
        Ders D(int id, string kod, byte? yariyil, int? sira, DersTuru tur = DersTuru.Zorunlu) =>
            new() { Id = id, Kod = kod, Ad = "Ders " + kod, Yariyil = yariyil, Sira = sira, Tur = tur, Kredi = 3, Akts = 5 };
        b.Mufredat = new Intibak.Web.Domain.Mufredat
        {
            Ad = "Sentetik",
            Dersler =
            [
                D(1, "ZOR301", 3, 1), D(2, "ZOR102", 1, 2), D(3, "ZOR101", 1, 1, DersTuru.OrtakZorunlu),
                D(4, "SEC001", null, null, DersTuru.Secmeli), D(5, "SEC002", null, null, DersTuru.Secmeli), D(6, "SEC003", 5, null, DersTuru.Secmeli),
            ],
        };
        // Hedefler ayrı nesnelerdir (izlenmeyen sorgudaki gibi); eşleşme ders kimliğiyle kurulmalı.
        void Esle(int sira, MuafiyetKarari karar, Ders hedef, params string[] kaynaklar) => b.Eslestirmeler.Add(new Eslestirme
        {
            Sira = sira, Karar = karar,
            Kaynaklar = [.. kaynaklar.Select((k, i) => new EslestirmeKaynagi
            {
                TranskriptDersi = new TranskriptDersi { Id = i, Sira = i, Kod = k, Ad = k, Kredi = 3, HarfNotu = HarfNotu.BB },
            })],
            Hedefler = [new() { Ders = hedef }],
        });
        Esle(1, MuafiyetKarari.BB, D(2, "ZOR102", 1, 2), "KAY1", "KAY2");
        Esle(2, MuafiyetKarari.MuafDegil, D(1, "ZOR301", 3, 1), "KAY3");
        Esle(3, MuafiyetKarari.AA, D(5, "SEC002", null, null, DersTuru.Secmeli), "KAY4");
        Esle(4, MuafiyetKarari.MuafDegil, D(6, "SEC003", 5, null, DersTuru.Secmeli), "KAY5");

        var (pdf, _, kitap) = Uret(b);
        using (kitap)
        {
            var satirlar = kitap.Worksheet("Müfredat Dersleri").RowsUsed().Skip(3).ToList();
            Assert.Equal(["ZOR101", "ZOR102", "ZOR301", "SEC002"], satirlar.Select(r => r.Cell(3).GetString()));
            Assert.Equal(["", "KAY1 (BB), KAY2 (BB)", "", "KAY4 (BB)"], satirlar.Select(r => r.Cell(7).GetString()));
            Assert.Equal(["", "BB", "", "AA"], satirlar.Select(r => r.Cell(8).GetString()));
            // Eşleştirme tablosu değişmez: "Muaf değil" kararları orada durur.
            Assert.Equal(4, kitap.Worksheet(1).RowsUsed().Count(r => r.Cell(2).GetString() == "Hedef"));
        }
        Assert.Contains("Müfredat Dersleri", pdf);
        Assert.Contains("ZOR101", pdf);
        Assert.DoesNotContain("SEC001", pdf);
        Assert.Equal(5 + 4 + 4, new KomisyonKarari(b, BasvuruPaneliGorunumu.Ayrinti(b, null)).SatirSayisi);
    }

    private static MuafiyetBasvurusu Karar() => new()
    {
        BasvuruNo = "B-123", OgrenciKullaniciId = "1",
        Ogrenci = new Kullanici { AdSoyad = "Örnek Öğrenci", UserName = "0001" },
        Durum = BasvuruDurumu.KararHazir, MuafAkts = 30, IntibakSinifi = 2,
        KararTamamlanmaZamani = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc),
    };

    private static (string Pdf, int SayfaSayisi, XLWorkbook Kitap) Uret(MuafiyetBasvurusu b)
    {
        var karar = new KomisyonKarari(b, BasvuruPaneliGorunumu.Ayrinti(b, null));
        using var pdf = PdfDocument.Open(karar.Pdf());
        var metin = string.Join(" ", pdf.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)));
        return (metin, pdf.NumberOfPages, new XLWorkbook(new MemoryStream(karar.Excel())));
    }
}
