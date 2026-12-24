using System.Text;
using Intibak.Web.Services.Ciktilar;
using Intibak.Web.ViewModels;

namespace Intibak.Tests.Panel;

public sealed class BasvuruListesiCsvTestleri
{
    [Fact]
    public void TirnakVeAyiriciyiKacar_FormulIfadesiniMetneCevirir()
    {
        var liste = new BasvuruListesiViewModel(1, "Güz", 1,
            [new(1, "M-1", "00123", "Çelik; \"Öğrenci\"", "\t=1+2\r\n", null, "Yeni", "")],
            null, null, []);

        var sonuc = Encoding.UTF8.GetString(BasvuruListesiCsv.Olustur(liste));
        Assert.EndsWith("\"M-1\";\"00123\";\"Çelik; \"\"Öğrenci\"\"\";\"' =1+2  \";\"\";\"Yeni\"\r\n", sonuc);
    }

    [Fact]
    public void ExcelAyniSutunlariYazar_FormulVeBastakiSifirMetinKalir()
    {
        var liste = new BasvuruListesiViewModel(1, "Güz", 1,
            [new(1, "M-1", "00123", "=1+2", "+Üniversite", new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc), "Yeni", "")],
            null, null, []);

        using var kitap = new ClosedXML.Excel.XLWorkbook(new MemoryStream(BasvuruListesiExcel.Olustur(liste)));
        var sayfa = kitap.Worksheet(1);
        Assert.Equal(["Başvuru no", "Öğrenci no", "Ad soyad", "Geldiği üniversite", "Gönderildi", "Durum"], sayfa.Row(1).CellsUsed().Select(h => h.GetString()));
        Assert.Equal(["M-1", "00123", "=1+2", "+Üniversite", "01.12.2026", "Yeni"], sayfa.Row(2).CellsUsed().Select(h => h.GetString()));
        Assert.All(sayfa.CellsUsed(), h => { Assert.False(h.HasFormula); Assert.Equal(ClosedXML.Excel.XLDataType.Text, h.DataType); });
    }
}
