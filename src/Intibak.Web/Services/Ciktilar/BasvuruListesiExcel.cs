using ClosedXML.Excel;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services.Ciktilar;

/// <summary>Başvuru listesinin Excel çıktısı (Yönerge Md. 32); sütunlar ve süzgeç CSV ile aynıdır.</summary>
public static class BasvuruListesiExcel
{
    public static byte[] Olustur(BasvuruListesiViewModel liste)
    {
        using var kitap = new XLWorkbook();
        var sayfa = kitap.AddWorksheet("Başvurular");
        double[] genislikler = [18, 16, 32, 40, 14, 24];
        for (int i = 0; i < genislikler.Length; i++)
        {
            sayfa.Column(i + 1).Width = genislikler[i];
            sayfa.Cell(1, i + 1).Value = BasvuruListesiCsv.Sutunlar[i];
        }
        sayfa.Row(1).Style.Font.SetBold();
        sayfa.SheetView.FreezeRows(1);

        int s = 1;
        foreach (var satir in liste.Satirlar)
        {
            s++;
            var alanlar = BasvuruListesiCsv.Alanlar(satir);
            // Değerler metin hücresidir: "=..." ile başlayan ad formül olmaz (KomisyonKarari ile aynı), numaradaki
            // baştaki sıfırlar korunur.
            for (int i = 0; i < alanlar.Length; i++) sayfa.Cell(s, i + 1).Value = alanlar[i] ?? "";
        }
        sayfa.Range(1, 1, s, genislikler.Length).SetAutoFilter();
        sayfa.PageSetup.SetRowsToRepeatAtTop(1, 1);
        sayfa.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sayfa.PageSetup.FitToPages(1, 0);

        using var akis = new MemoryStream();
        kitap.SaveAs(akis);
        return akis.ToArray();
    }
}
