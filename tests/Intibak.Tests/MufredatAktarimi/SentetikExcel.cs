using ClosedXML.Excel;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Tests.MufredatAktarimi;

/// <summary>SENTETİK TEST VERİSİ. <see cref="SentetikTablo"/>'daki sayfaları gerçek .xlsx baytlarına çevirir.</summary>
internal static class SentetikExcel
{
    /// <summary>Veritabanındaki referans kayıtlarıyla aynı listeler (proje notları §9).</summary>
    public static MufredatReferanslari Referanslar { get; } = new(
        [new("Türkçe", 1), new("İngilizce", 2)],
        [new("Teknik", 1), new("Sosyal", 2)]);

    public static byte[] Gecerli(Action<XLWorkbook>? degistir = null)
    {
        using var kitap = new XLWorkbook();
        foreach (var kaynak in SentetikTablo.GecerliSayfalar())
        {
            var sayfa = kitap.AddWorksheet(kaynak.Ad);
            for (var i = 0; i < kaynak.Basliklar.Count; i++) sayfa.Cell(1, i + 1).Value = kaynak.Basliklar[i];
            foreach (var satir in kaynak.Satirlar)
            {
                for (var i = 0; i < satir.Hucreler.Count; i++)
                {
                    var hucre = satir.Hucreler[i];
                    if (hucre.Sayi is { } sayi) sayfa.Cell(satir.ExcelSatirNo, i + 1).Value = sayi;
                    else if (hucre.Metin is { } metin) sayfa.Cell(satir.ExcelSatirNo, i + 1).Value = metin;
                }
            }
        }
        degistir?.Invoke(kitap);
        return Baytlar(kitap);
    }

    public static byte[] Baytlar(XLWorkbook kitap, bool formulleriHesapla = true)
    {
        using var akis = new MemoryStream();
        kitap.SaveAs(akis, new SaveOptions { EvaluateFormulasBeforeSaving = formulleriHesapla });
        return akis.ToArray();
    }
}
