using System.Text;
using Intibak.Web.Domain;
using Intibak.Web.Services.Ciktilar;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>Listenin ham satırı: ders kartı başına bir satır (Karar Y-13, geçici).</summary>
public sealed record SonucKaydi(string OgrenciNo, string AdSoyad, string DersKodu, string DersAdi, string KarsiUniversite,
    string KarsiDersKodu, string KarsiDersAdi, YazOkuluGorusu Gorus);

/// <summary>
/// Sonuç listesi (Yönerge Md. 20). Maskeli liste web içindir ve açıklama notu içerir; maskesiz liste Öğrenci İşleri
/// içindir ve not içermez. PDF ile CSV aynı satırlardan üretilir. Gerekçe hiçbir listede yer almaz; öğrenciye özeldir.
/// </summary>
public sealed class SonucListesi
{
    public static IReadOnlyList<string> Sutunlar { get; } =
        ["Öğrenci no", "Ad soyad", "Bölüm dersi", "Karşı üniversite", "Karşı ders", "Ön değerlendirme"];

    public string Baslik { get; }
    public bool Maskeli { get; }
    public IReadOnlyList<IReadOnlyList<string>> Satirlar { get; }

    /// <summary>Tablodan sonra yazılan açıklamalar.</summary>
    public IReadOnlyList<string> Notlar { get; }

    private SonucListesi(short yil, bool maskeli, IReadOnlyList<IReadOnlyList<string>> satirlar)
    {
        Baslik = $"{yil} Yaz Okulu Ön Değerlendirme Sonuç Listesi";
        Maskeli = maskeli;
        Satirlar = satirlar;
        Notlar = maskeli ? [YazOkuluMetinleri.OnDegerlendirmeNotu, YazOkuluMetinleri.TaslakBicim] : [YazOkuluMetinleri.TaslakBicim];
    }

    public static SonucListesi Olustur(short yil, IEnumerable<SonucKaydi> kayitlar, bool maskeli)
    {
        // Maskeli liste numara sırasında verilmez: sıra, gizlenen haneler hakkında bilgi taşır.
        var sirali = maskeli
            ? kayitlar.OrderBy(k => k.DersKodu, StringComparer.Ordinal).ThenBy(k => k.KarsiUniversite, StringComparer.Ordinal)
                .ThenBy(k => ListeMaskeleme.Numara(k.OgrenciNo), StringComparer.Ordinal)
            : kayitlar.OrderBy(k => k.OgrenciNo, StringComparer.Ordinal).ThenBy(k => k.DersKodu, StringComparer.Ordinal);
        return new SonucListesi(yil, maskeli, sirali.Select(k => (IReadOnlyList<string>)
        [
            maskeli ? ListeMaskeleme.Numara(k.OgrenciNo) : k.OgrenciNo,
            maskeli ? ListeMaskeleme.AdSoyad(k.AdSoyad) : k.AdSoyad,
            $"{k.DersKodu} {k.DersAdi}",
            k.KarsiUniversite,
            $"{k.KarsiDersKodu} {k.KarsiDersAdi}",
            YazOkuluMetinleri.GorusAdi(k.Gorus),
        ]).ToList());
    }

    /// <summary>UTF-8 (BOM'lu), noktalı virgül ayraçlı. Açıklamalar tablodan sonra boş satırla ayrılır.</summary>
    public byte[] Csv()
    {
        var metin = new StringBuilder();
        metin.AppendJoin(';', Sutunlar.Select(Hucre)).Append("\r\n");
        foreach (var satir in Satirlar) metin.AppendJoin(';', satir.Select(Hucre)).Append("\r\n");
        metin.Append("\r\n");
        foreach (var not in Notlar) metin.Append(Hucre(not)).Append("\r\n");
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(metin.ToString())];
    }

    public byte[] Pdf()
    {
        PdfYaziTipi.Hazirla();
        var belge = new Document();
        belge.Info.Title = Baslik;
        var normal = belge.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Arial";
        normal.Font.Size = 9;

        var bolum = belge.AddSection();
        var ayar = bolum.PageSetup;
        ayar.PageFormat = PageFormat.A4;
        ayar.LeftMargin = ayar.RightMargin = Unit.FromCentimeter(1.5);
        ayar.TopMargin = ayar.BottomMargin = Unit.FromCentimeter(2);
        ayar.FooterDistance = Unit.FromCentimeter(0.85);

        var baslik = bolum.AddParagraph(Baslik);
        baslik.Format.Alignment = ParagraphAlignment.Center;
        baslik.Format.Font.Bold = true;
        baslik.Format.Font.Size = 12;
        baslik.Format.SpaceAfter = Unit.FromPoint(10);

        var tablo = bolum.AddTable();
        tablo.Borders.Width = Unit.FromPoint(0.4);
        tablo.Borders.Color = Colors.Gray;
        tablo.LeftPadding = tablo.RightPadding = Unit.FromCentimeter(0.12);
        foreach (double cm in new[] { 2.3, 3.0, 4.0, 3.4, 3.4, 1.9 }) tablo.AddColumn(Unit.FromCentimeter(cm));
        var ust = tablo.AddRow();
        ust.HeadingFormat = true;
        ust.Format.Font.Bold = true;
        ust.Shading.Color = Colors.LightGray;
        for (var i = 0; i < Sutunlar.Count; i++) ust.Cells[i].AddParagraph(Sutunlar[i]);
        foreach (var satir in Satirlar)
        {
            var s = tablo.AddRow();
            for (var i = 0; i < satir.Count; i++) s.Cells[i].AddParagraph(satir[i]);
        }

        foreach (var not in Notlar) bolum.AddParagraph(not).Format.SpaceBefore = Unit.FromPoint(8);

        var alt = bolum.Footers.Primary.AddParagraph();
        alt.Format.Alignment = ParagraphAlignment.Right;
        alt.AddText("Sayfa ");
        alt.AddPageField();
        alt.AddText(" / ");
        alt.AddNumPagesField();

        lock (PdfYaziTipi.CizimKilidi)
        {
            var cizici = new PdfDocumentRenderer { Document = belge };
            cizici.RenderDocument();
            using var akis = new MemoryStream();
            cizici.PdfDocument.Save(akis, false);
            return akis.ToArray();
        }
    }

    // E-tablo uygulamasında öğrencinin yazdığı metin formül olarak çalıştırılmamalı (BasvuruListesiCsv ile aynı kural).
    private static string Hucre(string deger)
    {
        var metin = deger.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        if (metin.TrimStart().TrimStart('\uFEFF').TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') metin = "'" + metin;
        return "\"" + metin.Replace("\"", "\"\"") + "\"";
    }
}
