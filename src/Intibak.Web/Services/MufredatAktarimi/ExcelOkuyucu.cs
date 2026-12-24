using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>Okuma sonucu: ya dosya ya da kullanıcıya gösterilecek hata. <c>Neden</c> yalnızca günlük içindir.</summary>
public sealed record ExcelOkumaSonucu(AktarimDosyasi? Dosya, string? Hata, Exception? Neden = null);

/// <summary>
/// .xlsx dosyasını genel tablo modeline çevirir (Aşama B3, proje notları §10). Kuralları denetlemez; o iş doğrulayıcılarındır.
/// <list type="bullet">
/// <item>İçerik güvenilmezdir: önce ZIP yapısı, girdi sayısı ve <b>gerçekte açılan</b> toplam boyut denetlenir; dosya ancak
/// ondan sonra ClosedXML'e verilir.</item>
/// <item>Formüller hesaplanmaz; Excel'in dosyaya yazdığı son sonuç okunur. Sonucu olmayan formül boş sayılmaz, hatadır.</item>
/// <item>Sayılar <c>double</c> olarak taşınır; decimal'e çevirme ve ondalık denetimi <see cref="HucreAyristirici"/>'dedir.</item>
/// <item>Tarih, saat ve DOĞRU/YANLIŞ hücreleri tahmin edilmez: Türkçe Excel "3.5" yazılınca 3 Mayıs tarihini saklar.</item>
/// </list>
/// </summary>
public static class ExcelOkuyucu
{
    public const string Uzanti = ".xlsx";
    public const string IcerikTuru = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>Yüklenen (sıkıştırılmış) dosyanın üst sınırı: 5 MB.</summary>
    public const long EnBuyukBoyut = 5 * 1024 * 1024;

    /// <summary>Sıkıştırılmış içeriğin açıldığında toplam üst sınırı: 30 MB.</summary>
    public const long EnBuyukAcilmisBoyut = 30 * 1024 * 1024;

    public const int EnFazlaGirdi = 500;
    public const int EnFazlaSatir = 5_000;
    public const int EnFazlaSutun = 100;

    private const string Okunamadi = "Dosya okunamadı; geçerli bir Excel çalışma kitabı (.xlsx) değil veya bozuk.";

    // Şifreli .xlsx ve eski .xls dosyalarının ortak (OLE) imzası.
    private static ReadOnlySpan<byte> OleImzasi => [0xD0, 0xCF, 0x11, 0xE0];
    private static ReadOnlySpan<byte> ZipImzasi => [0x50, 0x4B, 0x03, 0x04];

    /// <summary>Ad ve boyut denetimi; içerik belleğe alınmadan önce yapılır. Sorun yoksa null.</summary>
    public static string? YuklemeHatasi(string dosyaAdi, long boyut)
    {
        if (!string.Equals(Path.GetExtension(dosyaAdi), Uzanti, StringComparison.OrdinalIgnoreCase))
            return "Yalnızca .xlsx uzantılı Excel dosyası yüklenebilir.";
        if (boyut <= 0) return "Dosya boş.";
        return boyut > EnBuyukBoyut ? $"Dosya en fazla {EnBuyukBoyut / (1024 * 1024)} MB olabilir." : null;
    }

    public static ExcelOkumaSonucu Oku(byte[] icerik)
    {
        ArgumentNullException.ThrowIfNull(icerik);
        try
        {
            if (PaketHatasi(icerik) is { } paketHatasi) return new ExcelOkumaSonucu(null, paketHatasi);

            using var akis = new MemoryStream(icerik, writable: false);
            using var kitap = new XLWorkbook(akis);
            var sayfalar = new List<AktarimSayfasi>();
            foreach (var sayfa in kitap.Worksheets)
            {
                if (!OkunacakMi(sayfa.Name))
                {
                    // Açıklama ve tanınmayan sayfaların yalnızca adı gerekir (yapı doğrulaması uyarı üretir).
                    sayfalar.Add(new AktarimSayfasi(sayfa.Name, [], []));
                    continue;
                }

                var sonSatir = sayfa.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 0;
                var sonSutun = sayfa.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber() ?? 0;
                if (sonSatir > EnFazlaSatir || sonSutun > EnFazlaSutun)
                {
                    return new ExcelOkumaSonucu(null,
                        $"'{sayfa.Name}' sayfası çok büyük; bir sayfada en fazla {EnFazlaSatir} satır ve {EnFazlaSutun} sütun okunur.");
                }
                sayfalar.Add(SayfaOku(sayfa, sonSatir, sonSutun));
            }
            return new ExcelOkumaSonucu(new AktarimDosyasi(sayfalar), null);
        }
        catch (Exception hata) when (hata is not OutOfMemoryException)
        {
            // Bozuk bir dosyada paket kitaplıkları çok farklı istisnalar fırlatır; hepsi aynı anlama gelir: dosya okunamadı.
            return new ExcelOkumaSonucu(null, Okunamadi, hata);
        }
    }

    /// <summary>
    /// ZIP düzeyinde denetim. Boyut, başlıkta yazan değere güvenilmeden girdiler gerçekten açılarak ölçülür ve sınır
    /// aşılınca hemen durulur; açılan veri saklanmaz.
    /// </summary>
    private static string? PaketHatasi(byte[] icerik)
    {
        if (icerik.AsSpan().StartsWith(OleImzasi))
            return "Dosya parola korumalı ya da eski .xls biçiminde. Parolayı kaldırıp .xlsx olarak yeniden kaydedin.";
        if (!icerik.AsSpan().StartsWith(ZipImzasi)) return Okunamadi;

        using var arsiv = new ZipArchive(new MemoryStream(icerik, writable: false), ZipArchiveMode.Read);
        if (arsiv.Entries.Count > EnFazlaGirdi) return "Dosyanın iç yapısı bir müfredat şablonu için çok büyük; dosya reddedildi.";
        if (arsiv.GetEntry("[Content_Types].xml") is null || arsiv.GetEntry("xl/workbook.xml") is null) return Okunamadi;
        if (arsiv.Entries.Any(g => g.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
            return "Dosya makro içeriyor. Makrosuz Excel çalışma kitabı (.xlsx) olarak kaydedip yeniden yükleyin.";

        long toplam = 0;
        var tampon = new byte[81920];
        foreach (var girdi in arsiv.Entries)
        {
            using var akis = girdi.Open();
            int okunan;
            while ((okunan = akis.Read(tampon)) > 0)
            {
                toplam += okunan;
                if (toplam > EnBuyukAcilmisBoyut)
                    return $"Dosyanın açılmış içeriği {EnBuyukAcilmisBoyut / (1024 * 1024)} MB sınırını aşıyor; dosya reddedildi.";
            }
        }
        return null;
    }

    private static bool OkunacakMi(string ad) =>
        TurkceKarsilastirma.AdEsit(ad, MufredatSablonu.MufredatSayfasi)
        || TurkceKarsilastirma.AdEsit(ad, MufredatSablonu.KaynakFarklari.Ad)
        || MufredatSablonu.TabloSayfalari.Any(s => TurkceKarsilastirma.AdEsit(ad, s.Ad));

    // İlk satır her zaman başlıktır; satır numaraları Excel'de görünen numaralardır. Boş satırlar burada elenir.
    private static AktarimSayfasi SayfaOku(IXLWorksheet sayfa, int sonSatir, int sonSutun)
    {
        if (sonSatir == 0) return new AktarimSayfasi(sayfa.Name, [], []);

        var basliklar = Satir(sayfa, 1, sonSutun).Hucreler.Select(Baslik).ToList();
        var satirlar = new List<AktarimSatiri>();
        for (var no = 2; no <= sonSatir; no++)
        {
            var satir = Satir(sayfa, no, sonSutun);
            if (!satir.BosMu) satirlar.Add(satir);
        }
        return new AktarimSayfasi(sayfa.Name, basliklar, satirlar);
    }

    private static AktarimSatiri Satir(IXLWorksheet sayfa, int no, int sonSutun)
    {
        var hucreler = new HucreDegeri[sonSutun];
        for (var i = 0; i < sonSutun; i++) hucreler[i] = Hucre(sayfa.Cell(no, i + 1));
        return new AktarimSatiri(no, hucreler);
    }

    private static string Baslik(HucreDegeri hucre) =>
        hucre.Tur == HucreTuru.Sayi ? hucre.Sayi!.Value.ToString(CultureInfo.InvariantCulture) : hucre.Metin ?? "";

    private static HucreDegeri Hucre(IXLCell hucre)
    {
        // CachedValue formülü hesaplatmaz; formül olmayan hücrede Value ile aynıdır.
        var deger = hucre.CachedValue;
        switch (deger.Type)
        {
            case XLDataType.Blank:
                return hucre.HasFormula
                    ? HucreDegeri.Okunamadi("formül sonucu yok",
                        "Formülün hesaplanmış sonucu dosyada yok. Dosyayı Excel'de açıp kaydedin veya değeri doğrudan yazın.")
                    : HucreDegeri.Bos;
            case XLDataType.Text:
                return HucreDegeri.MetinOlarak(deger.GetText());
            case XLDataType.Number:
                return HucreDegeri.SayiOlarak(deger.GetNumber());
            case XLDataType.Error:
                return HucreDegeri.HataOlarak(HataKodu(deger.GetError()));
            case XLDataType.Boolean:
                return HucreDegeri.Okunamadi("mantıksal değer", "Hücrede DOĞRU/YANLIŞ değeri var; metin veya sayı girin.");
            default:
                return HucreDegeri.Okunamadi("tarih",
                    "Excel bu değeri tarih veya saat olarak saklamış. Hücre biçimini Genel ya da Metin yapıp değeri yeniden yazın.");
        }
    }

    private static string HataKodu(XLError hata) => hata switch
    {
        XLError.CellReference => "#REF!",
        XLError.IncompatibleValue => "#VALUE!",
        XLError.DivisionByZero => "#DIV/0!",
        XLError.NameNotRecognized => "#NAME?",
        XLError.NoValueAvailable => "#N/A",
        XLError.NullValue => "#NULL!",
        XLError.NumberInvalid => "#NUM!",
        _ => "Excel hatası",
    };
}
