using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.Panel;
using Intibak.Web.ViewModels;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;


namespace Intibak.Web.Services.Ciktilar;

/// <summary>
/// Komisyon kararının PDF ve Excel çıktısı (Yönerge Md. 14). İki tablo vardır: değerlendirilen eşleştirmeler ve yarıyıl
/// sırasıyla müfredat dersleri. Müfredat tablosunda zorunlu ve ortak zorunlu derslerin tamamı yer alır, muaf sayılmayanın
/// karşısı boştur; seçmeli havuz derslerinden yalnızca muaf sayılanlar gösterilir (yüzlerce seçilmemiş ders tabloyu
/// okunmaz kılar). Çıktı yalnızca bölüm panelinden ve üst yazı ekinden verilir; öğrenciye gösterilmez (Md. 16).
/// </summary>
public sealed class KomisyonKarari
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private const string Baslik = "Komisyon Kararı";
    private const string MufredatBasligi = "Müfredat Dersleri";
    private const string Uyari = "Bu değerlendirme Fakülte Yönetim Kurulu kararı değildir.";
    private static readonly string[] Sutunlar = ["No", "Ders", "Kod", "Ders adı", "Kredi", "AKTS", "Not", "Karar"];
    private static readonly string[] MufredatSutunlari = ["Yarıyıl", "Tür", "Kod", "Ders adı", "Kredi", "AKTS", "Karşılığı", "Karar"];
    private readonly List<string> bilgiler = [];
    private readonly List<string> notlar = [];
    private readonly List<Satir> satirlar = [];
    private readonly List<MufredatSatiri> mufredatSatirlari = [];
    private readonly string[] imzalar;

    /// <summary>İki tablodaki toplam ders satırı (işlem kaydı için).</summary>
    public int SatirSayisi => satirlar.Count + mufredatSatirlari.Count;

    private record Satir(int No, string Tur, string Kod, string Ad, decimal Kredi, decimal? Akts,
        string Not, string Karar);

    private record MufredatSatiri(byte? Yariyil, string Tur, string Kod, string Ad, decimal Kredi, decimal Akts,
        string Karsilik, string Karar);

    public KomisyonKarari(MuafiyetBasvurusu b, BasvuruAyrintisiViewModel bilgi)
    {
        if (b.Durum is not (BasvuruDurumu.KararHazir or BasvuruDurumu.UstYaziHazir or BasvuruDurumu.DekanligaGonderildi) || b.MuafAkts is null || b.KararTamamlanmaZamani is null)
            throw new InvalidOperationException("Komisyon kararı tamamlanmamış.");

        var tarih = TurkiyeZamani.Yerel(b.KararTamamlanmaZamani.Value);
        bilgiler.Add($"Başvuru {b.BasvuruNo}   |   {bilgi.DonemAdi}   |   {tarih:dd.MM.yyyy HH:mm}");
        bilgiler.Add($"Öğrenci: {bilgi.AdSoyad}   |   Numara: {bilgi.OgrenciNo}");
        bilgiler.Add($"Önceki kurum: {bilgi.GeldigiUniversite} / {bilgi.GeldigiFakulteProgram}");
        bilgiler.Add($"Müfredat: {b.Mufredat?.Ad}   |   Kayıt şekli: {bilgi.KayitSekli}");
        bilgiler.Add($"Muaf AKTS: {Sayi(b.MuafAkts)}   |   Sınıf: {Sayi(b.IntibakSinifi)}   |   Yarıyıl: {Sayi(b.IntibakYariyili)}");

        int no = 0;
        foreach (var e in b.Eslestirmeler.OrderBy(e => e.Sira).ThenBy(e => e.Id))
        {
            no++;
            var karar = IntibakKurallari.KararAdi(e.Karar!.Value);
            foreach (var d in e.Kaynaklar.Select(k => k.TranskriptDersi).OrderBy(d => d.Sira).ThenBy(d => d.Id))
                satirlar.Add(new(no, "Kaynak", d.Kod, d.Ad, d.Kredi, d.Akts,
                    BasvuruPaneliGorunumu.NotAdi(d.HarfNotu), karar));
            foreach (var d in e.Hedefler.Select(h => h.Ders).OrderBy(d => d.Yariyil).ThenBy(d => d.Sira).ThenBy(d => d.Id))
                satirlar.Add(new(no, "Hedef", d.Kod, d.Ad, d.Kredi, d.Akts, "—", karar));
        }
        MufredatSatirlariniEkle(b);
        notlar.Add("Aynı numaralı dersler bir eşleştirmedir. Not, kaynak dersteki başarı notudur.");
        if (b.Eslestirmeler.Any(e => e.Karar == MuafiyetKarari.M))
            notlar.Add("M: Notsuz başarılı ders, ortalamaya katılmaz.");
        if (mufredatSatirlari.Count > 0)
            notlar.Add("Müfredat derslerinde karşısı boş olan dersten muafiyet yoktur. Seçmeli derslerden yalnızca muaf sayılanlar listelenir.");
        notlar.Add(Uyari);
        // Her satır ayrı paragraf/hücre olur: uzun not sayfalara bölünebilir ve Excel'in satır yüksekliği sınırını aşmaz.
        if (!string.IsNullOrWhiteSpace(b.KomisyonNotu))
            notlar.AddRange(("Komisyon notu: " + b.KomisyonNotu.Trim()).ReplaceLineEndings("\n")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        var uyeler = b.KararImzalari is null ? [] : JsonSerializer.Deserialize<KomisyonImzasi[]>(b.KararImzalari)!;
        imzalar = uyeler.OrderByDescending(u => u.Baskan)
            .Select(u => $"{u.Ad} · {u.Gorev}     İmza: ____________________").ToArray();
    }

    private void MufredatSatirlariniEkle(MuafiyetBasvurusu b)
    {
        // Kimlikle eşleştirilir: izlenmeyen sorguda aynı ders iki ayrı nesne olarak gelebilir.
        var muaflar = b.Eslestirmeler.Where(e => e.Karar != MuafiyetKarari.MuafDegil).OrderBy(e => e.Sira).ThenBy(e => e.Id)
            .SelectMany(e => e.Hedefler.Select(h => (h.Ders.Id, Eslestirme: e)))
            .ToLookup(x => x.Id, x => x.Eslestirme);
        foreach (var d in (b.Mufredat?.Dersler ?? []).Where(d => d.Tur != DersTuru.Secmeli || muaflar.Contains(d.Id))
            .OrderBy(d => d.Yariyil ?? byte.MaxValue).ThenBy(d => d.Sira ?? int.MaxValue).ThenBy(d => d.Kod, StringComparer.Ordinal))
        {
            var kaynaklar = muaflar[d.Id].SelectMany(e => e.Kaynaklar.Select(k => k.TranskriptDersi).OrderBy(k => k.Sira).ThenBy(k => k.Id));
            mufredatSatirlari.Add(new(d.Yariyil, MufredatGorunumu.TurAdi(d.Tur), d.Kod, d.Ad, d.Kredi, d.Akts,
                string.Join(", ", kaynaklar.Select(k => $"{k.Kod} ({BasvuruPaneliGorunumu.NotAdi(k.HarfNotu)})")),
                string.Join(", ", muaflar[d.Id].Select(e => IntibakKurallari.KararAdi(e.Karar!.Value)))));
        }
    }

    private static string Sayi(decimal? n) => n?.ToString("0.##", Tr) ?? "—";

    public byte[] Excel()
    {
        using var kitap = new XLWorkbook();
        var sayfa = kitap.AddWorksheet(Baslik);
        double[] genislikler = [6, 12, 19, 46, 10, 10, 18, 16];
        for (int i = 0; i < genislikler.Length; i++) sayfa.Column(i + 1).Width = genislikler[i];
        int s = 0;
        void Metin(string metin)
        {
            s++;
            sayfa.Range(s, 1, s, Sutunlar.Length).Merge().FirstCell().Value = metin;
            sayfa.Row(s).Height = 18 * Math.Ceiling(metin.Length / 105d);
        }
        Metin(Baslik);
        sayfa.Row(1).Height = 26;
        sayfa.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(16);
        foreach (var bilgi in bilgiler) Metin(bilgi);
        int bas = ++s;
        for (int i = 0; i < Sutunlar.Length; i++) sayfa.Cell(s, i + 1).Value = Sutunlar[i];
        var ust = sayfa.Range(s, 1, s, Sutunlar.Length);
        ust.Style.Fill.BackgroundColor = XLColor.FromHtml("#194663");
        ust.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
        sayfa.SheetView.FreezeRows(s);
        foreach (var r in satirlar)
        {
            s++;
            sayfa.Cell(s, 1).Value = r.No;
            sayfa.Cell(s, 2).Value = r.Tur;
            sayfa.Cell(s, 3).Value = r.Kod;
            sayfa.Cell(s, 4).Value = r.Ad;
            sayfa.Cell(s, 5).Value = r.Kredi;
            if (r.Akts is decimal akts) sayfa.Cell(s, 6).Value = akts;
            sayfa.Cell(s, 7).Value = r.Not;
            sayfa.Cell(s, 8).Value = r.Karar;
            if (r.No % 2 == 1) sayfa.Range(s, 1, s, 8).Style.Fill.BackgroundColor = XLColor.AliceBlue;
        }
        sayfa.Range(bas, 1, s, 8).SetAutoFilter();
        foreach (var not in notlar) Metin(not);
        foreach (var imza in imzalar) Metin(imza);
        sayfa.RangeUsed()!.Style.Alignment.WrapText = true;
        sayfa.PageSetup.SetRowsToRepeatAtTop(1, bas);
        sayfa.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sayfa.PageSetup.FitToPages(1, 0);
        if (mufredatSatirlari.Count > 0) MufredatSayfasi(kitap);
        using var akis = new MemoryStream();
        kitap.SaveAs(akis);
        return akis.ToArray();
    }

    // Ayrı sayfa: kendi başlığı, süzgeci ve yazdırma başlığı olur; ilk sayfadaki imza ve notlar yerinde kalır.
    private void MufredatSayfasi(XLWorkbook kitap)
    {
        var sayfa = kitap.AddWorksheet(MufredatBasligi);
        double[] genislikler = [10, 15, 19, 46, 10, 10, 24, 14];
        for (int i = 0; i < genislikler.Length; i++) sayfa.Column(i + 1).Width = genislikler[i];
        sayfa.Range(1, 1, 1, genislikler.Length).Merge().FirstCell().Value = bilgiler[0];
        sayfa.Range(2, 1, 2, genislikler.Length).Merge().FirstCell().Value = bilgiler[1];
        const int bas = 3;
        for (int i = 0; i < MufredatSutunlari.Length; i++) sayfa.Cell(bas, i + 1).Value = MufredatSutunlari[i];
        var ust = sayfa.Range(bas, 1, bas, MufredatSutunlari.Length);
        ust.Style.Fill.BackgroundColor = XLColor.FromHtml("#194663");
        ust.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
        sayfa.SheetView.FreezeRows(bas);
        int s = bas;
        foreach (var r in mufredatSatirlari)
        {
            s++;
            if (r.Yariyil is { } yariyil) sayfa.Cell(s, 1).Value = yariyil;
            sayfa.Cell(s, 2).Value = r.Tur;
            sayfa.Cell(s, 3).Value = r.Kod;
            sayfa.Cell(s, 4).Value = r.Ad;
            sayfa.Cell(s, 5).Value = r.Kredi;
            sayfa.Cell(s, 6).Value = r.Akts;
            if (r.Karsilik.Length > 0) sayfa.Cell(s, 7).Value = r.Karsilik;
            if (r.Karar.Length > 0) sayfa.Cell(s, 8).Value = r.Karar;
            if (r.Yariyil % 2 == 1) sayfa.Range(s, 1, s, 8).Style.Fill.BackgroundColor = XLColor.AliceBlue;
        }
        sayfa.Range(bas, 1, s, 8).SetAutoFilter();
        sayfa.RangeUsed()!.Style.Alignment.WrapText = true;
        sayfa.PageSetup.SetRowsToRepeatAtTop(1, bas);
        sayfa.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sayfa.PageSetup.FitToPages(1, 0);
    }

    static KomisyonKarari()
    {
        PdfYaziTipi.Hazirla();
    }

    public byte[] Pdf()
    {
        var belge = new Document();
        belge.Info.Title = Baslik;
        var normal = belge.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Arial";
        normal.Font.Size = 10;
        normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(5);
        var bolum = belge.AddSection();
        var ayar = bolum.PageSetup;
        ayar.PageFormat = PageFormat.A4;
        ayar.Orientation = Orientation.Landscape;
        ayar.LeftMargin = ayar.RightMargin = Unit.FromCentimeter(1.5);
        ayar.TopMargin = ayar.BottomMargin = Unit.FromCentimeter(1.8);
        ayar.FooterDistance = Unit.FromCentimeter(0.8);
        var alt = bolum.Footers.Primary.AddParagraph();
        alt.AddText(bilgiler[0] + "     |     Sayfa ");
        alt.AddPageField();
        alt.AddText(" / ");
        alt.AddNumPagesField();
        var baslik = bolum.AddParagraph(Baslik);
        baslik.Format.Font.Size = 17;
        baslik.Format.Font.Bold = true;
        foreach (var bilgi in bilgiler) bolum.AddParagraph(bilgi);
        Table Tablo(double[] genislikler, string[] sutunlar)
        {
            var tablo = bolum.AddTable();
            tablo.Borders.Width = Unit.FromPoint(0.35);
            tablo.Borders.Color = Colors.LightGray;
            tablo.Format.Font.Size = 9;
            tablo.Format.SpaceBefore = tablo.Format.SpaceAfter = Unit.FromPoint(4);
            foreach (double cm in genislikler) tablo.AddColumn(Unit.FromCentimeter(cm));
            var ust = Ekle(tablo, false, sutunlar);
            ust.HeadingFormat = true;
            ust.Format.Font.Bold = true;
            ust.Format.Font.Color = Colors.White;
            ust.Shading.Color = Color.FromRgb(25, 70, 99);
            return tablo;
        }
        static Row Ekle(Table tablo, bool renkli, params string[] hucreler)
        {
            var satir = tablo.AddRow();
            if (renkli) satir.Shading.Color = Colors.AliceBlue;
            for (int i = 0; i < hucreler.Length; i++) satir.Cells[i].AddParagraph(hucreler[i]);
            return satir;
        }
        var eslesmeler = Tablo([1.1, 2, 3.4, 9.2, 1.6, 1.6, 3.1, 2.9], Sutunlar);
        foreach (var r in satirlar)
            Ekle(eslesmeler, r.No % 2 == 1, r.No.ToString(Tr), r.Tur, r.Kod, r.Ad, Sayi(r.Kredi), Sayi(r.Akts), r.Not, r.Karar);
        if (mufredatSatirlari.Count > 0)
        {
            var altBaslik = bolum.AddParagraph(MufredatBasligi);
            altBaslik.Format.Font.Bold = true;
            altBaslik.Format.Font.Size = 12;
            altBaslik.Format.SpaceBefore = Unit.FromPoint(14);
            altBaslik.Format.KeepWithNext = true;
            var mufredat = Tablo([1.6, 2.5, 3, 8.4, 1.5, 1.5, 4.2, 2.2], MufredatSutunlari);
            foreach (var r in mufredatSatirlari)
                Ekle(mufredat, r.Yariyil % 2 == 1, r.Yariyil?.ToString(Tr) ?? "—", r.Tur, r.Kod, r.Ad, Sayi(r.Kredi), Sayi(r.Akts), r.Karsilik, r.Karar);
        }
        foreach (var not in notlar) bolum.AddParagraph(not).Format.SpaceBefore = Unit.FromPoint(5);
        foreach (var imza in imzalar) bolum.AddParagraph(imza).Format.SpaceBefore = Unit.FromPoint(10);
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

