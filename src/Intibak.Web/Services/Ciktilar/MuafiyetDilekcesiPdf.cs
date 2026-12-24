using System.Globalization;
using Intibak.Web.Domain;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Intibak.Web.Services.Ciktilar;

public static class MuafiyetDilekcesiPdf
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private const string FormKodu = "TF-ÖİŞL-03";
    private const string Onizleme = "TASLAK ÖNİZLEME";

    /// <summary>Resmî TF-ÖİŞL-03 (03.08.2026) formunun PDF düzeni ve ilk başvuruya ait ders talebi eki.</summary>
    public static byte[] Olustur(DilekceVerisi veri)
    {
        PdfYaziTipi.Hazirla();
        // Metin ölçümü de yazı tipi durumunu kullandığından yalnızca çizim değil, bütün üretim kilitlenir.
        lock (PdfYaziTipi.CizimKilidi) return Uret(veri);
    }

    private static byte[] Uret(DilekceVerisi veri)
    {
        var belge = new Document();
        belge.Info.Title = $"{FormKodu} İntibak / Ders Muafiyet Talep Dilekçesi";
        var normal = belge.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Arial";
        normal.Font.Size = 10;
        normal.ParagraphFormat.SpaceAfter = 0;
        var bolum = belge.AddSection();
        bolum.PageSetup.PageFormat = PageFormat.A4;
        bolum.PageSetup.LeftMargin = bolum.PageSetup.RightMargin = Unit.FromPoint(42.55);
        bolum.PageSetup.TopMargin = Unit.FromPoint(29);
        bolum.PageSetup.BottomMargin = Unit.FromPoint(26);
        var tasanAlanlar = new List<(string Baslik, string Deger)>();
        using var olcum = XGraphics.CreateMeasureContext(new XSize(595, 842), XGraphicsUnit.Point, XPageDirection.Downwards);
        var olcumFontu = new XFont("Arial", 10, XFontStyleEx.Regular);

        string Alan(string baslik, string? deger, double genislik)
        {
            if (string.IsNullOrWhiteSpace(deger)) return "";
            if (!deger.Any(char.IsControl) && olcum.MeasureString(deger, olcumFontu).Width <= genislik) return deger;
            if (baslik != "Adı ve soyadı") tasanAlanlar.Add((baslik, deger)); // Ek başında ad soyad her zaman tam yazılır.
            return "Dilekçe ekindedir.";
        }

        var ust = Tablo(bolum, 85.4, 278.8, 145.5);
        var ustSatir = Satir(ust, 81, "", "", "");
        using (var logo = typeof(MuafiyetDilekcesiPdf).Assembly.GetManifestResourceStream("Intibak.ResmiDilekceLogosu.png")
            ?? throw new InvalidOperationException("Resmî dilekçe logosu bulunamadı."))
        using (var akis = new MemoryStream())
        {
            logo.CopyTo(akis);
            var resim = ustSatir.Cells[0].AddImage("base64:" + Convert.ToBase64String(akis.ToArray()));
            resim.Width = Unit.FromPoint(70);
            resim.LockAspectRatio = true;
        }
        ustSatir.Cells[0].Format.Alignment = ParagraphAlignment.Center;
        var kurum = ustSatir.Cells[1].AddParagraph("T.C.\nSELÇUK ÜNİVERSİTESİ\nTEKNOLOJİ FAKÜLTESİ DEKANLIĞINA");
        kurum.Format.Font.Name = "Times New Roman";
        kurum.Format.Font.Size = 12;
        kurum.Format.Font.Bold = true;
        kurum.Format.Alignment = ParagraphAlignment.Center;
        var surum = ustSatir.Cells[2].AddParagraph("Doküman No   TF-ÖİŞL-03\nRevizyon Tarihi   03.08.2026\nSayfa No   1 / 1");
        surum.Format.Font.Size = 9;

        if (veri.Taslak)
        {
            var taslak = bolum.AddParagraph(Onizleme);
            taslak.Format.Alignment = ParagraphAlignment.Right;
            taslak.Format.Font.Bold = true;
            taslak.Format.SpaceBefore = taslak.Format.SpaceAfter = Unit.FromPoint(4);
        }
        else Aralik(bolum, 8);

        var baslik = Tablo(bolum, 264.85, 84.95, 159.9);
        var baslikSatiri = Satir(baslik, 25.5, "İNTİBAK / DERS MUAFİYET TALEP DİLEKÇESİ", "TARİH",
            veri.GonderimTarihi?.ToString("dd.MM.yyyy", Tr) ?? "");
        baslikSatiri.Cells[0].Format.Font.Bold = true;
        Aralik(bolum, 5);

        var kimlik = Tablo(bolum, 83.7, 181.05, 85, 159.95);
        Satir(kimlik, 25.5, "ADI VE SOYADI", Alan("Adı ve soyadı", veri.AdSoyad, 168), "ÖĞRENCİ NO", veri.OgrenciNo);
        Satir(kimlik, 25.5, "T.C. KİMLİK NO", "", "BÖLÜMÜ", "Bilgisayar Mühendisliği");
        Satir(kimlik, 25.5, "CEP TEL. NO", OgrenciProfiliKurallari.TelefonuBicimle(veri.CepTelefonu), "ÖĞRETİM TÜRÜ",
            $"{Kutu(veri.OgretimTuru == OgretimTuru.Normal)} N.Ö.       {Kutu(false)} İ.Ö.");
        Aralik(bolum, 5);

        var kayit = Tablo(bolum, 49.4, 21.25, 139.5, 22.85, 155.7, 121);
        kayit.Format.Font.Size = 9;
        var ilkKayit = Satir(kayit, 38, "KAYIT ŞEKLİ", Kutu(veri.GirisTuru == GirisTuru.KurumlarArasiYatayGecis),
            "Akademik ortalamaya (GANO) göre kurumlararası yatay geçiş",
            Kutu(veri.GirisTuru == GirisTuru.MerkeziYerlestirme), "Merkezi Yerleştirme (Ek Madde 1)\nPuanına göre Yatay Geçiş",
            "Diğer\n(Aşağıya belirtiniz)");
        ilkKayit.Cells[0].MergeDown = 1;
        ilkKayit.Cells[0].Format.Font.Size = 10;
        var diger = veri.GirisTuru is GirisTuru.Yks or GirisTuru.Af ? OgrenciProfiliKurallari.Ad(veri.GirisTuru) : "";
        Satir(kayit, 45.35, "", Kutu(veri.GirisTuru == GirisTuru.KurumIciYatayGecis),
            "Akademik ortalamaya göre kurum içi yatay geçiş", Kutu(veri.GirisTuru == GirisTuru.DikeyGecis),
            "Dikey Geçiş (DGS)", diger);
        Aralik(bolum, 5);

        var onceki = Tablo(bolum, 219.5, 290.2);
        Satir(onceki, 20, "GELDİĞİ ÜNİVERSİTE", Alan("Geldiği üniversite", veri.GeldigiUniversite, 278));
        Satir(onceki, 20, "GELDİĞİ FAKÜLTE/BÖLÜM – MYO/PROGRAM", Alan("Geldiği fakülte/bölüm – MYO/program", veri.GeldigiFakulteProgram, 278));
        Aralik(bolum, 9);

        var talep = Tablo(bolum, 30.8, 49.45, 429.45);
        var normalTalep = Satir(talep, 22, Kutu(veri.TalepTuru is MuafiyetTalebiTuru.TumUygunDersler or MuafiyetTalebiTuru.SecilenDersler),
            "Ekte sunduğum belgelere göre Bölüm tarafından uygun görülen derslerden muaf olmak istiyorum.", "");
        normalTalep.Cells[1].MergeRight = 1;
        // İlk başvuru formunda yeniden değerlendirme talebi ve buna ait gerekçe kullanılmaz.
        var itiraz = Satir(talep, 22, Kutu(false), "Aşağıda belirttiğim gerekçeden dolayı intibakımın yeniden değerlendirilmesini istiyorum:", "");
        itiraz.Cells[1].MergeRight = 1;
        var gerekce = Satir(talep, 92, "GEREKÇESİ", "", "");
        gerekce.Cells[0].MergeRight = 1;
        Aralik(bolum, 8);
        bolum.AddParagraph("Muafiyet talebinin kapsamı ve talep edilen dersler dilekçe ekindedir.").Format.Font.Size = 9;
        Aralik(bolum, 12);
        var arz = bolum.AddParagraph("Gereğini saygılarımla arz ederim.\nÖğrencinin İmzası ………….…………………………….");
        arz.Format.Alignment = ParagraphAlignment.Right;
        Aralik(bolum, 14);
        bolum.AddParagraph("EKLER (Ek belgeler eksik olduğunda intibak işlemi yapılmaz):").Format.Font.Bold = true;
        bolum.AddParagraph("Transkript (E-Devlet üzerinden alınmış barkodlu transkript veya ıslak imzalı ve mühürlü transkript)");
        bolum.AddParagraph("Dersin alındığı üniversitenin ders içerikleri");
        Aralik(bolum, 20);
        var dipnot = bolum.AddParagraph("______________________________________________________\n*Normal şartlarda, yatay geçişi kabul edilen öğrencinin intibak için başvuru yapmasına gerek yoktur. İstisnai durumlarda ve/veya çeşitli sebeplerle yeniden değerlendirme gerektiğinde, öğrenci tarafından bu form doldurulur. Gerekçeli itiraz için bu form ile yeniden intibak talebi süresi intibak raporunun ilanından itibaren 1 haftadır. Aynı dersler için itiraz sadece bir kez yapılabilir.");
        dipnot.Format.Font.Size = 9;

        var renderer = new PdfDocumentRenderer { Document = belge };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        EkSayfalariEkle(pdf, veri, tasanAlanlar);
        using var cikti = new MemoryStream();
        pdf.Save(cikti, false);
        return cikti.ToArray();
    }

    private static string Kutu(bool secili) => secili ? "[X]" : "[ ]";

    private static Table Tablo(Section bolum, params double[] sutunlar)
    {
        var tablo = bolum.AddTable();
        tablo.Borders.Width = Unit.FromPoint(0.5);
        tablo.LeftPadding = tablo.RightPadding = Unit.FromPoint(4);
        tablo.TopPadding = tablo.BottomPadding = Unit.FromPoint(2);
        foreach (var genislik in sutunlar) tablo.AddColumn(Unit.FromPoint(genislik));
        return tablo;
    }

    private static Row Satir(Table tablo, double yukseklik, params string[] alanlar)
    {
        var satir = tablo.AddRow();
        satir.Height = Unit.FromPoint(yukseklik);
        satir.HeightRule = RowHeightRule.AtLeast;
        satir.VerticalAlignment = VerticalAlignment.Center;
        for (int i = 0; i < alanlar.Length; i++)
            if (alanlar[i].Length > 0) satir.Cells[i].AddParagraph(alanlar[i]);
        return satir;
    }

    private static void Aralik(Section bolum, double noktalar)
    {
        var p = bolum.AddParagraph();
        p.Format.LineSpacingRule = LineSpacingRule.Exactly;
        p.Format.LineSpacing = Unit.FromPoint(noktalar);
    }

    // Formun dışına taşan gerçek alan değerleri ve talep ayrıntıları ek sayfalarda okunabilir biçimde kalır.
    private static void EkSayfalariEkle(PdfDocument pdf, DilekceVerisi veri, IReadOnlyList<(string Baslik, string Deger)> tasanAlanlar)
    {
        const double kenar = 48;
        const double satirYuksekligi = 15;
        var yazi = new XFont("Arial", 10, XFontStyleEx.Regular);
        var kalin = new XFont("Arial", 10, XFontStyleEx.Bold);
        var baslik = new XFont("Arial", 13, XFontStyleEx.Bold);
        XGraphics? cizim = null;
        double y = 0, alt = 0, genislik = 0;
        var ekSayfasi = 0;

        void YeniSayfa()
        {
            cizim?.Dispose();
            var sayfa = pdf.AddPage();
            sayfa.Size = PdfSharp.PageSize.A4;
            cizim = XGraphics.FromPdfPage(sayfa);
            genislik = sayfa.Width.Point - 2 * kenar;
            alt = sayfa.Height.Point - 55;
            ekSayfasi++;
            y = kenar;
            cizim.DrawString($"{FormKodu} Dilekçe Eki", baslik, XBrushes.Black, kenar, y);
            if (veri.Taslak)
                cizim.DrawString(Onizleme, kalin, XBrushes.Black, new XRect(kenar, 28, genislik, 16), XStringFormats.TopRight);
            y += 21;
            cizim.DrawString($"Başvuru no: {veri.BasvuruNo}   •   Öğrenci no: {veri.OgrenciNo}", yazi, XBrushes.Black, kenar, y);
            cizim.DrawString($"Ek sayfa {ekSayfasi}", yazi, XBrushes.Black, new XRect(kenar, alt + 20, genislik, 15), XStringFormats.TopRight);
            y += 24;
        }

        void MetinYaz(string metin, XFont font)
        {
            foreach (var satir in SatirlaraBol(cizim!, font, metin, genislik))
            {
                if (y > alt) YeniSayfa();
                cizim!.DrawString(satir, font, XBrushes.Black, kenar, y);
                y += satirYuksekligi;
            }
        }

        try
        {
            YeniSayfa();
            MetinYaz($"Adı ve soyadı: {veri.AdSoyad}", kalin);
            foreach (var (alan, deger) in tasanAlanlar) MetinYaz($"{alan}: {deger}", yazi);
            y += 8;
            var talep = veri.TalepTuru switch
            {
                MuafiyetTalebiTuru.TumUygunDersler => "Uygun olan tüm derslerden muaf olmak istiyorum.",
                MuafiyetTalebiTuru.SecilenDersler => "Yalnızca seçtiğim derslerden muafiyet istiyorum.",
                _ => "Muafiyet talebi henüz seçilmedi.",
            };
            MetinYaz(talep, kalin);
            if (veri.TalepTuru == MuafiyetTalebiTuru.SecilenDersler && !string.IsNullOrWhiteSpace(veri.Gerekce))
                MetinYaz($"Diğer derslerden muafiyet istenmeme gerekçesi: {veri.Gerekce}", yazi);
            y += 10;
            MetinYaz("Muafiyet talep edilen dersler (ders kodu, adı, AKTS)", kalin);
            if (veri.Dersler.Count == 0) MetinYaz("Henüz ders seçilmedi.", yazi);
            for (int i = 0; i < veri.Dersler.Count; i++)
            {
                var ders = veri.Dersler[i];
                var akts = ders.Akts?.ToString("0.##", Tr) ?? "Belirtilmedi";
                MetinYaz($"{i + 1}. {ders.Kod} - {ders.Ad} / AKTS: {akts}", yazi);
            }
        }
        finally { cizim?.Dispose(); }
    }

    private static IReadOnlyList<string> SatirlaraBol(XGraphics cizim, XFont font, string metin, double genislik)
    {
        var satirlar = new List<string>();
        foreach (var paragraf in metin.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var satir = "";
            foreach (var kelime in paragraf.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var aday = satir.Length == 0 ? kelime : $"{satir} {kelime}";
                if (cizim.MeasureString(aday, font).Width <= genislik)
                {
                    satir = aday;
                    continue;
                }
                if (satir.Length > 0) satirlar.Add(satir);
                satir = "";
                // Boşluksuz uzun alanlar da kırpılmadan birden çok satıra ayrılır.
                var ogeler = StringInfo.GetTextElementEnumerator(kelime);
                while (ogeler.MoveNext())
                {
                    var og = ogeler.GetTextElement();
                    if (satir.Length > 0 && cizim.MeasureString(satir + og, font).Width > genislik)
                    {
                        satirlar.Add(satir);
                        satir = "";
                    }
                    satir += og;
                }
            }
            satirlar.Add(satir);
        }
        return satirlar;
    }
}
