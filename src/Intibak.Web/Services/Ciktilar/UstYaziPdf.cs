using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;

namespace Intibak.Web.Services.Ciktilar;

public record UstYaziOgrencisi(string BasvuruNo, string OgrenciNo, string AdSoyad,
    decimal MuafAkts, byte Sinif, byte Yariyil);

public record YaziIlgisi(string Sayi, DateOnly Tarih);

public static class UstYaziPdf
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private const string Konu = "Muafiyet ve intibak komisyonu kararları";

    public static BelgeSablonu MetniOlustur(BelgeAyarlariIcerigi ayarlar, IReadOnlyList<YaziIlgisi> ilgiler,
        string donem, DateOnly hazirlanma, DateOnly toplanti, TimeOnly saat, string gecisTuru, int ogrenciSayisi)
    {
        var baskan = ayarlar.Baskan;
        return ayarlar.Sablon.Doldur(new Dictionary<string, string>
        {
            ["{YAZI_TARIHI}"] = hazirlanma.ToString("dd.MM.yyyy", Tr),
            ["{TOPLANTI_TARIHI}"] = toplanti.ToString("dd.MM.yyyy", Tr),
            ["{TOPLANTI_SAATI}"] = saat.ToString("HH:mm", Tr),
            ["{GECIS_TURU}"] = gecisTuru,
            ["{DONEM}"] = donem,
            ["{EK_SAYISI}"] = ogrenciSayisi.ToString(Tr),
            ["{OGRENCI_SAYISI}"] = ogrenciSayisi.ToString(Tr),
            ["{GELEN_YAZILAR}"] = string.Join('\n', ilgiler.Select(IlgiMetni)),
            [BelgeSablonu.BaskanDegiskeni] = baskan is null ? "" : $"{baskan.Ad}\n{baskan.Gorev}",
        });
    }

    private static string IlgiMetni(YaziIlgisi yazi) =>
        $"{yazi.Tarih.ToString("dd.MM.yyyy", Tr)} tarihli ve {yazi.Sayi} sayılı yazınız.";

    public static byte[] Olustur(int numara, IReadOnlyList<YaziIlgisi> ilgiler, string donem, DateOnly hazirlanma,
        DateOnly toplanti, TimeOnly saat, string gecisTuru,
        IReadOnlyList<UstYaziOgrencisi> ogrenciler, BelgeAyarlariIcerigi? ayarlar = null)
    {
        PdfYaziTipi.Hazirla();
        var metinler = MetniOlustur(ayarlar ?? BelgeAyarlariIcerigi.Varsayilan, ilgiler, donem,
            hazirlanma, toplanti, saat, gecisTuru, ogrenciler.Count);

        var belge = new Document();
        belge.Info.Title = Konu;
        var normal = belge.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Arial";
        normal.Font.Size = 11;
        normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(6);

        var bolum = belge.AddSection();
        var ayar = bolum.PageSetup;
        ayar.PageFormat = PageFormat.A4;
        ayar.LeftMargin = ayar.RightMargin = Unit.FromCentimeter(2.25);
        ayar.TopMargin = ayar.BottomMargin = Unit.FromCentimeter(2);
        ayar.FooterDistance = Unit.FromCentimeter(0.85);

        var kurum = bolum.AddParagraph(metinler.Baslik);
        kurum.Format.Alignment = ParagraphAlignment.Center;
        kurum.Format.Font.Bold = true;
        kurum.Format.SpaceAfter = Unit.FromPoint(18);

        bolum.AddParagraph($"Yazı tarihi: {hazirlanma.ToString("dd.MM.yyyy", Tr)}");
        bolum.AddParagraph($"Kurum içi kayıt numarası: {numara.ToString(Tr)}");
        bolum.AddParagraph($"Konu: {Konu}");
        var muhatap = bolum.AddParagraph("TEKNOLOJİ FAKÜLTESİ DEKANLIĞINA");
        muhatap.Format.Alignment = ParagraphAlignment.Center;
        muhatap.Format.Font.Bold = true;
        muhatap.Format.SpaceBefore = muhatap.Format.SpaceAfter = Unit.FromPoint(12);
        if (ilgiler.Count > 0)
        {
            var ilgi = bolum.AddParagraph("İlgi:");
            foreach (var yazi in ilgiler)
            {
                ilgi.AddLineBreak();
                ilgi.AddText(IlgiMetni(yazi));
            }
        }

        bolum.AddParagraph($"Komisyon toplantısı: {toplanti.ToString("dd.MM.yyyy", Tr)} – {saat.ToString("HH:mm", Tr)}");
        bolum.AddParagraph($"Geçiş türü: {gecisTuru}");

        foreach (var satir in metinler.Govde.Split('\n'))
            bolum.AddParagraph(satir).Format.FirstLineIndent = Unit.FromCentimeter(0.8);
        if (bolum.LastParagraph is { } sonSatir)
            sonSatir.Format.SpaceAfter = Unit.FromPoint(12);

        var tablo = bolum.AddTable();
        tablo.Borders.Width = Unit.FromPoint(0.4);
        tablo.Borders.Color = Colors.Gray;
        tablo.Format.Font.Size = 9;
        tablo.Format.SpaceBefore = tablo.Format.SpaceAfter = Unit.FromPoint(4);
        tablo.LeftPadding = tablo.RightPadding = Unit.FromCentimeter(0.15);
        foreach (double cm in new[] { 3.1, 2.8, 4.6, 2.1, 1.7, 2.2 })
            tablo.AddColumn(Unit.FromCentimeter(cm));

        var baslik = tablo.AddRow();
        baslik.HeadingFormat = true;
        baslik.Format.Font.Bold = true;
        baslik.Shading.Color = Colors.LightGray;
        string[] sutunlar = ["Başvuru No", "Öğrenci No", "Ad Soyad", "Muaf AKTS", "Sınıf", "Yarıyıl"];
        for (int i = 0; i < sutunlar.Length; i++)
            baslik.Cells[i].AddParagraph(sutunlar[i]);

        foreach (var ogrenci in ogrenciler)
        {
            var satir = tablo.AddRow();
            satir.Cells[0].AddParagraph(ogrenci.BasvuruNo);
            satir.Cells[1].AddParagraph(ogrenci.OgrenciNo);
            satir.Cells[2].AddParagraph(ogrenci.AdSoyad);
            satir.Cells[3].AddParagraph(ogrenci.MuafAkts.ToString("0.##", Tr));
            satir.Cells[4].AddParagraph(ogrenci.Sinif.ToString(Tr));
            satir.Cells[5].AddParagraph(ogrenci.Yariyil.ToString(Tr));
        }

        if (!string.IsNullOrWhiteSpace(metinler.Imza))
        {
            var imza = bolum.AddParagraph(metinler.Imza);
            imza.Format.Alignment = ParagraphAlignment.Right;
            imza.Format.SpaceBefore = Unit.FromPoint(12);
            imza.Format.KeepTogether = true;
        }
        var ek = bolum.AddParagraph(metinler.Ekler);
        ek.Format.SpaceBefore = Unit.FromPoint(12);

        var alt = bolum.Footers.Primary.AddParagraph();
        alt.Format.Alignment = ParagraphAlignment.Right;
        alt.Format.Font.Size = 9;
        alt.AddText($"Yazı tarihi: {hazirlanma.ToString("dd.MM.yyyy", Tr)}   |   Sayfa ");
        alt.AddPageField();
        alt.AddText(" / ");
        alt.AddNumPagesField();

        lock (PdfYaziTipi.CizimKilidi)
        {
            var renderer = new PdfDocumentRenderer { Document = belge };
            renderer.RenderDocument();
            using var akis = new MemoryStream();
            renderer.PdfDocument.Save(akis, false);
            return akis.ToArray();
        }
    }
}
