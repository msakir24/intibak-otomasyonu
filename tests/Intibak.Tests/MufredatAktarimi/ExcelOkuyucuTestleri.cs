using System.IO.Compression;
using ClosedXML.Excel;
using Intibak.Web.Services.MufredatAktarimi;
using S = Intibak.Web.Services.MufredatAktarimi.MufredatSablonu;

namespace Intibak.Tests.MufredatAktarimi;

/// <summary>.xlsx → tablo modeli (B3): hücre türleri, satır numaraları ve güvenilmeyen dosyaya karşı sınırlar.</summary>
public class ExcelOkuyucuTestleri
{
    private const int KrediSutunu = 4;

    private static (AktarilacakMufredat? Mufredat, AktarimBildirimleri Bildirimler) Dogrula(byte[] icerik)
    {
        var okuma = ExcelOkuyucu.Oku(icerik);
        Assert.Null(okuma.Hata);
        var bildirimler = new AktarimBildirimleri();
        return (MufredatKaydedici.Dogrula(okuma.Dosya!, SentetikExcel.Referanslar, bildirimler), bildirimler);
    }

    private static byte[] KrediHucresi(Action<IXLCell> ayarla, bool hesapla = true)
    {
        using var kitap = new XLWorkbook(new MemoryStream(SentetikExcel.Gecerli()));
        ayarla(kitap.Worksheet(S.Dersler.Ad).Cell(2, KrediSutunu));
        return SentetikExcel.Baytlar(kitap, hesapla);
    }

    private static void TekKrediHatasi(byte[] icerik, string mesajParcasi)
    {
        var (mufredat, bildirimler) = Dogrula(icerik);
        Assert.Null(mufredat);
        var hata = Assert.Single(bildirimler.Hatalar);
        Assert.Equal((S.Dersler.Ad, 2, S.Kredi), (hata.Sayfa, hata.Satir, hata.Sutun));
        Assert.Contains(mesajParcasi, hata.Mesaj);
    }

    // ---- Uçtan uca ----

    [Fact]
    public void GecerliDosyaDogrulanir()
    {
        var (mufredat, bildirimler) = Dogrula(SentetikExcel.Gecerli());

        Assert.Empty(bildirimler.Tumu);
        Assert.NotNull(mufredat);
        Assert.Equal("TEST MÜFREDATI (sentetik)", mufredat.Ad);
        Assert.Equal((short)2026, mufredat.YazOkuluYili);
        Assert.Equal(["TST101", "TST301"], mufredat.Dersler.Select(d => d.Kod));
        Assert.Equal(3m, mufredat.Dersler[0].Kredi);
        Assert.Null(mufredat.Dersler[1].Yariyil);
        Assert.Equal(1, Assert.Single(mufredat.SecimKurallari).Sira);
        Assert.Equal(new AktarilacakHavuzDersi("HVZ-T", "TST301"), Assert.Single(mufredat.HavuzDersleri));
    }

    [Fact]
    public void AtlananBosSatirlarExcelSatirNumarasiniBozmaz()
    {
        var icerik = SentetikExcel.Gecerli(kitap =>
        {
            var sayfa = kitap.Worksheet(S.Dersler.Ad);
            sayfa.Cell(9, 1).Value = "TST900";
        });

        var (_, bildirimler) = Dogrula(icerik);

        Assert.NotEmpty(bildirimler.Hatalar);
        Assert.All(bildirimler.Hatalar, h => Assert.Equal(9, h.Satir));
    }

    [Fact]
    public void TaninmayanSayfaVeSutunYalnizcaUyaridir()
    {
        var icerik = SentetikExcel.Gecerli(kitap =>
        {
            kitap.AddWorksheet("Notlarım").Cell(1, 1).Value = "x";
            kitap.AddWorksheet(S.AciklamaSayfasi).Cell(1, 1).Value = "okunmaz";
            kitap.Worksheet(S.Dersler.Ad).Cell(1, 20).Value = "Ek sütun";
        });

        var (mufredat, bildirimler) = Dogrula(icerik);

        Assert.NotNull(mufredat);
        Assert.Equal(["Notlarım", S.Dersler.Ad], bildirimler.Uyarilar.Select(u => u.Sayfa));
    }

    // ---- Sayısal hücre → decimal (B2 kuralları) ----

    [Fact]
    public void KayanNoktaKalintisiReddettirmez()
    {
        var (mufredat, bildirimler) = Dogrula(KrediHucresi(h => h.Value = 0.1 + 0.2));

        Assert.Empty(bildirimler.Hatalar);
        Assert.Equal(0.3m, mufredat!.Dersler[0].Kredi);
    }

    [Theory]
    [InlineData(3.456, "ondalık basamak")]
    [InlineData(-1, "Sıfırdan küçük")]
    [InlineData(1000, "En fazla 999,99")]
    public void GecersizSayisalHucreYuvarlanmazReddedilir(double deger, string mesaj) =>
        TekKrediHatasi(KrediHucresi(h => h.Value = deger), mesaj);

    [Theory]
    [InlineData("3,5")]
    [InlineData("3.5")]
    public void MetinHucresindekiOndalikOkunur(string metin)
    {
        var (mufredat, _) = Dogrula(KrediHucresi(h => h.Value = metin));

        Assert.Equal(3.5m, mufredat!.Dersler[0].Kredi);
    }

    // ---- Formül, hata, tarih ve mantıksal hücreler ----

    [Fact]
    public void FormulunHesaplanmisDegeriOkunur()
    {
        var (mufredat, bildirimler) = Dogrula(KrediHucresi(h => h.FormulaA1 = "1+1.5"));

        Assert.Empty(bildirimler.Hatalar);
        Assert.Equal(2.5m, mufredat!.Dersler[0].Kredi);
    }

    [Fact]
    public void DosyadakiSonucFormulYenidenHesaplanmadanKullanilir()
    {
        // Formül 1+1, dosyaya yazılmış son sonuç 4: okuyucu hesaplama yapmaz, Excel'in yazdığı sonucu alır.
        var icerik = GirdiDegistir(KrediHucresi(h => h.FormulaA1 = "1+1"), g => g.StartsWith("xl/worksheets/", StringComparison.Ordinal),
            xml => System.Text.RegularExpressions.Regex.Replace(xml, @"(<(?:x:)?f>1\+1</(?:x:)?f><(?:x:)?v>)2(<)", "${1}4$2"));

        Assert.Equal(4m, Dogrula(icerik).Mufredat!.Dersler[0].Kredi);
    }

    [Fact]
    public void SonucuOlmayanFormulBosSayilmazHatadir() =>
        TekKrediHatasi(KrediHucresi(h => h.FormulaA1 = "1+1", hesapla: false), "hesaplanmış sonucu dosyada yok");

    [Fact]
    public void ExcelHataHucresiKonumuylaRaporlanir() =>
        TekKrediHatasi(KrediHucresi(h => h.Value = XLError.NoValueAvailable), "#N/A");

    [Fact]
    public void TariheDonusmusSayiTahminEdilmez() =>
        TekKrediHatasi(KrediHucresi(h => h.Value = new DateTime(2026, 5, 3)), "tarih veya saat olarak saklamış");

    [Fact]
    public void MantiksalHucreHatadir() => TekKrediHatasi(KrediHucresi(h => h.Value = true), "DOĞRU/YANLIŞ");

    // ---- Dosya türü ve boyutu ----

    [Theory]
    [InlineData("mufredat.xls", 100, ".xlsx uzantılı")]
    [InlineData("mufredat.xlsm", 100, ".xlsx uzantılı")]
    [InlineData("mufredat", 100, ".xlsx uzantılı")]
    [InlineData("mufredat.xlsx", 0, "boş")]
    [InlineData("mufredat.xlsx", ExcelOkuyucu.EnBuyukBoyut + 1, "en fazla 5 MB")]
    public void AdVeBoyutDenetlenir(string ad, long boyut, string mesaj) =>
        Assert.Contains(mesaj, ExcelOkuyucu.YuklemeHatasi(ad, boyut));

    [Fact]
    public void SinirdakiBoyutVeBuyukHarfliUzantiKabulEdilir() =>
        Assert.Null(ExcelOkuyucu.YuklemeHatasi("MUFREDAT.XLSX", ExcelOkuyucu.EnBuyukBoyut));

    private static string Hata(byte[] icerik)
    {
        var okuma = ExcelOkuyucu.Oku(icerik);
        Assert.Null(okuma.Dosya);
        return okuma.Hata!;
    }

    [Fact]
    public void ZipOlmayanIcerikReddedilir()
    {
        Assert.Contains("geçerli bir Excel", Hata("bu bir excel değil"u8.ToArray()));
        Assert.Contains("geçerli bir Excel", Hata([]));
    }

    [Fact]
    public void ParolaliVeyaEskiBicimAnlasilirIletiVerir() =>
        Assert.Contains("parola korumalı", Hata([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]));

    [Fact]
    public void KesilmisDosyaIstisnaFirlatmaz()
    {
        var icerik = SentetikExcel.Gecerli();
        Assert.Contains("geçerli bir Excel", Hata(icerik[..(icerik.Length / 2)]));
    }

    [Fact]
    public void CalismaKitabiOlmayanZipReddedilir() => Assert.Contains("geçerli bir Excel", Hata(Zip(("belge.txt", "x"u8.ToArray()))));

    [Fact]
    public void BozukSayfaXmliIstisnaFirlatmaz()
    {
        var icerik = GirdiDegistir(SentetikExcel.Gecerli(), g => g.StartsWith("xl/worksheets/", StringComparison.Ordinal), _ => "<bozuk");
        Assert.Contains("geçerli bir Excel", Hata(icerik));
    }

    [Fact]
    public void MakroluDosyaReddedilir() =>
        Assert.Contains("makro", Hata(Zip(("[Content_Types].xml", []), ("xl/workbook.xml", []), ("xl/vbaProject.bin", [1]))));

    [Fact]
    public void ZipBombasiAcilmisBoyutaGoreReddedilir()
    {
        var icerik = Zip(("[Content_Types].xml", []), ("xl/workbook.xml", []), ("xl/media/a.bin", new byte[ExcelOkuyucu.EnBuyukAcilmisBoyut + 1]));

        Assert.True(icerik.Length < 1024 * 1024, "Bomba, yükleme sınırının çok altında olmalı.");
        Assert.Contains("30 MB sınırını aşıyor", Hata(icerik));
    }

    /// <summary>Başlıktaki açılmış boyut 1 bayt olarak sahtelenir; denetim başlığa güvenmez.</summary>
    [Fact]
    public void SahteBoyutBasligiBombayiGizleyemez()
    {
        var icerik = Zip(("[Content_Types].xml", []), ("xl/workbook.xml", []), ("xl/media/a.bin", new byte[ExcelOkuyucu.EnBuyukAcilmisBoyut + 1]));
        var gercek = BitConverter.GetBytes((uint)(ExcelOkuyucu.EnBuyukAcilmisBoyut + 1));
        for (var i = icerik.AsSpan().IndexOf(gercek); i >= 0; i = icerik.AsSpan().IndexOf(gercek)) BitConverter.GetBytes(1u).CopyTo(icerik, i);

        Assert.NotNull(Hata(icerik));
    }

    [Fact]
    public void CokGirdiliPaketReddedilir()
    {
        var girdiler = Enumerable.Range(0, ExcelOkuyucu.EnFazlaGirdi + 1).Select(i => ($"g{i}.xml", Array.Empty<byte>()));
        Assert.Contains("iç yapısı", Hata(Zip([.. girdiler])));
    }

    [Theory]
    [InlineData(ExcelOkuyucu.EnFazlaSatir + 1, 1)]
    [InlineData(1, ExcelOkuyucu.EnFazlaSutun + 1)]
    [InlineData(1_048_576, 16_384)]
    public void CokBuyukSayfaTaranmadanReddedilir(int satir, int sutun)
    {
        var icerik = SentetikExcel.Gecerli(k => k.Worksheet(S.Dersler.Ad).Cell(satir, sutun).Value = "x");
        Assert.Contains("çok büyük", Hata(icerik));
    }

    // ---- Boş şablon ----

    [Fact]
    public void BosSablonYapiDenetiminiGecerVeOrnekVeriIcermez()
    {
        var okuma = ExcelOkuyucu.Oku(MufredatSablonuExcel.Olustur(SentetikExcel.Referanslar));
        var bildirimler = new AktarimBildirimleri();

        var yapi = YapiDogrulayici.Dogrula(okuma.Dosya!, bildirimler);

        Assert.Empty(bildirimler.Tumu);
        Assert.NotNull(yapi);
        Assert.All(new[] { yapi.Dersler, yapi.SecmeliHavuzlar, yapi.SecimKurallari, yapi.HavuzDersleri }, t => Assert.Empty(t.VeriSatirlari));
        Assert.Equal(S.MufredatAlanlari, yapi.MufredatAlanlari.Keys);
        Assert.All(yapi.MufredatAlanlari.Values, a => Assert.True(a.Deger.BosMu));
    }

    [Theory]
    [InlineData("Dersler", S.OgretimDili, "Türkçe,İngilizce")]
    [InlineData("Dersler", S.DersTuru, "Zorunlu,Ortak zorunlu,Seçmeli")]
    [InlineData("Dersler", S.YazOkulu, "Açılıyor,Açılmıyor")]
    [InlineData("Seçmeli Havuzlar", S.HavuzTuru, "Teknik,Sosyal")]
    public void SablondaListeDegerliSutunlarAcilirListelidir(string sayfaAdi, string sutunAdi, string beklenen)
    {
        using var kitap = new XLWorkbook(new MemoryStream(MufredatSablonuExcel.Olustur(SentetikExcel.Referanslar)));
        var sayfa = kitap.Worksheet(sayfaAdi);
        var sutun = sayfa.Row(1).CellsUsed().Single(h => h.GetString() == sutunAdi).Address.ColumnNumber;

        var kural = sayfa.Cell(2, sutun).GetDataValidation();

        Assert.Equal(XLAllowedValues.List, kural.AllowedValues);
        Assert.True(kural.InCellDropdown);
        var adres = kural.Value.TrimStart('=').Split('!');
        Assert.Equal(S.AciklamaSayfasi, adres[0].Trim('\''));
        Assert.Equal(beklenen.Split(','), kitap.Worksheet(S.AciklamaSayfasi).Range(adres[1]).Cells().Select(h => h.GetString()));
    }

    [Fact]
    public void DoldurulmusSablonIceAktarilabilir()
    {
        using var kitap = new XLWorkbook(new MemoryStream(MufredatSablonuExcel.Olustur(SentetikExcel.Referanslar)));
        kitap.Worksheet(S.MufredatSayfasi).Cell(2, 2).Value = "TEST MÜFREDATI (sentetik)";
        var dersler = kitap.Worksheet(S.Dersler.Ad);
        XLCellValue[] ders = ["007", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu"];
        for (var i = 0; i < ders.Length; i++) dersler.Cell(2, i + 1).Value = ders[i];

        var (mufredat, bildirimler) = Dogrula(SentetikExcel.Baytlar(kitap));

        Assert.Empty(bildirimler.Tumu);
        Assert.Equal("007", Assert.Single(mufredat!.Dersler).Kod);
    }

    // ---- Yardımcılar ----

    private static byte[] Zip(params (string Ad, byte[] Icerik)[] girdiler)
    {
        using var akis = new MemoryStream();
        using (var arsiv = new ZipArchive(akis, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (ad, icerik) in girdiler)
            {
                using var girdi = arsiv.CreateEntry(ad).Open();
                girdi.Write(icerik);
            }
        }
        return akis.ToArray();
    }

    private static byte[] GirdiDegistir(byte[] icerik, Func<string, bool> secici, Func<string, string> degistir)
    {
        using var kaynak = new ZipArchive(new MemoryStream(icerik), ZipArchiveMode.Read);
        return Zip([.. kaynak.Entries.Select(g =>
        {
            using var okuyucu = new StreamReader(g.Open());
            var metin = okuyucu.ReadToEnd();
            return (g.FullName, System.Text.Encoding.UTF8.GetBytes(secici(g.FullName) ? degistir(metin) : metin));
        })]);
    }
}
