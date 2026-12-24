using System.Text.RegularExpressions;
using Intibak.Web.Services.Ciktilar;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Intibak.Tests.Kabul;

/// <summary>
/// Yönerge Md. 33 kabul testi 6: "Aynı gelen yazıdaki üç öğrencinin kararı tek üst yazıda birleşir; ek sayısı ve ilgi doğru
/// dolar." Bu dosya yalnızca SQL'siz kısmı sınar: üç öğrenci için üst yazı metni ve PDF çıktısı. Üç başvurunun tek üst yazıya
/// bağlanması (veritabanı birleştirmesi) SQL gerektirir ve `SqlYazismaTestleri.UcBasvuruTekUstYazidaBirlesirVeGonderimKaliciOlur`
/// içindedir; bu ortamda atlanır. Veriler sentetiktir.
/// </summary>
public class KabulTest06UstYaziTestleri
{
    private static readonly DateOnly Hazirlanma = new(2026, 12, 15);
    private static readonly DateOnly Toplanti = new(2026, 12, 14);
    private static readonly TimeOnly Saat = new(9, 30);

    private static readonly UstYaziOgrencisi[] UcOgrenci =
    [
        new("M-2026-00001", "100000301", "Birinci Öğrenci", 30m, 2, 3),
        new("M-2026-00002", "100000302", "İkinci Öğrenci", 12.5m, 1, 2),
        new("M-2026-00003", "100000303", "Çağla Şahin", 48m, 2, 4),
    ];

    private static readonly YaziIlgisi[] TekGelenYazi = [new("E-100-42", new DateOnly(2026, 12, 9))];

    private static string[] Sayfalar(byte[] pdf)
    {
        using var belge = PdfDocument.Open(pdf);
        return belge.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)).ToArray();
    }

    [Fact]
    public void Kabul06_UcOgrenciIcinEkSayisiUcOlur()
    {
        var metin = UstYaziPdf.MetniOlustur(BelgeAyarlariIcerigi.Varsayilan, TekGelenYazi, "2026–2027 Güz",
            Hazirlanma, Toplanti, Saat, "DGS", UcOgrenci.Length);

        Assert.Equal("Ek: 3 komisyon kararı", metin.Ekler);
        Assert.DoesNotContain("{", metin.Govde + metin.Baslik + metin.Imza + metin.Ekler);
    }

    [Fact]
    public void Kabul06_OzelSablondaEkVeOgrenciSayisiUcOlur()
    {
        var ayarlar = new BelgeAyarlariIcerigi(
            new("Başlık", "{GELEN_YAZILAR}", "{KOMISYON_BASKANI}", "Ek: {EK_SAYISI} karar, {OGRENCI_SAYISI} öğrenci"),
            []);

        var metin = UstYaziPdf.MetniOlustur(ayarlar, TekGelenYazi, "2026–2027 Güz", Hazirlanma, Toplanti, Saat, "DGS", UcOgrenci.Length);

        Assert.Equal("Ek: 3 karar, 3 öğrenci", metin.Ekler);
    }

    [Fact]
    public void Kabul06_AyniGelenYazidakiUcOgrenciTekPdfteTekIlgiyleBirlesir()
    {
        var sayfalar = Sayfalar(UstYaziPdf.Olustur(7, TekGelenYazi, "2026–2027 Güz", Hazirlanma, Toplanti, Saat, "DGS", UcOgrenci));
        var tumu = string.Join('\n', sayfalar);

        // Tek belge, tek ilgi satırı (aynı gelen yazı üç kez yazılmaz).
        Assert.Equal(1, Regex.Count(tumu, Regex.Escape("09.12.2026 tarihli ve E-100-42 sayılı yazınız.")));
        Assert.Contains("Ek: 3 komisyon kararı", tumu);
        Assert.Contains("Kurum içi kayıt numarası: 7", tumu);

        // Üç öğrencinin her biri tablodadır; öğrenci başına tam bir satır.
        foreach (var o in UcOgrenci)
        {
            Assert.Equal(1, Regex.Count(tumu, Regex.Escape(o.OgrenciNo)));
            Assert.Contains(o.AdSoyad, tumu);
        }
        Assert.Contains("12,5", tumu);
        Assert.Contains("48", tumu);
    }

    [Fact]
    public void Kabul06_IkiFarkliGelenYaziIcinIkiIlgiSatiriYazilir()
    {
        YaziIlgisi[] ilgiler = [.. TekGelenYazi, new("E-100-43", new DateOnly(2026, 12, 10))];

        var tumu = string.Join('\n', Sayfalar(UstYaziPdf.Olustur(8, ilgiler, "2026–2027 Güz", Hazirlanma, Toplanti, Saat, "DGS", UcOgrenci)));

        Assert.Contains("09.12.2026 tarihli ve E-100-42 sayılı yazınız.", tumu);
        Assert.Contains("10.12.2026 tarihli ve E-100-43 sayılı yazınız.", tumu);
        Assert.Contains("Ek: 3 komisyon kararı", tumu);
    }
}
