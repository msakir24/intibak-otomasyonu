using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>
/// ÖSYM taban puan tablosunun CSV içe aktarması (Yönerge Md. 26). Sütunlar projenin kendi şablonudur: gerçek ÖSYM dosyası
/// görülmediği için onun başlıkları tahmin edilmedi. Ayraç noktalı virgül, kodlama UTF-8. Sütunlar adlarıyla bulunur;
/// tek hata varsa hiçbir satır dönmez.
/// </summary>
public static partial class OsymTabanPuanCsv
{
    public const int KodEnUzun = 20;
    public const int AdEnUzun = 250;
    public const int PuanToplamBasamak = 9;

    /// <summary>ÖSYM'nin puan hassasiyeti doğrulanmadı; daha uzun değer yuvarlanmaz, reddedilir (Karar Y-2).</summary>
    public const int PuanOndalikBasamak = 5;

    private const string Sayfa = "Taban puanlar";

    private const string Kod = "Program kodu", Universite = "Üniversite", UniversiteTuru = "Üniversite türü", Birim = "Fakülte / Yüksekokul",
        Program = "Program", PuanTuru = "Puan türü", OgretimTuru = "Öğretim türü", Burs = "Burs durumu", Puan = "En küçük puan";

    public static IReadOnlyList<string> Sutunlar { get; } =
        [Kod, Universite, UniversiteTuru, Birim, Program, PuanTuru, OgretimTuru, Burs, Puan];

    public static IReadOnlyList<ListeSecenegi<OsymPuanTuru>> PuanTurleri { get; } =
        [new("SAY", OsymPuanTuru.Say), new("EA", OsymPuanTuru.Ea), new("SÖZ", OsymPuanTuru.Soz), new("DİL", OsymPuanTuru.Dil), new("TYT", OsymPuanTuru.Tyt)];

    public static IReadOnlyList<ListeSecenegi<OsymUniversiteTuru>> UniversiteTurleri { get; } =
        [new("Devlet", OsymUniversiteTuru.Devlet), new("Vakıf", OsymUniversiteTuru.Vakif), new("Diğer", OsymUniversiteTuru.Diger)];

    public static IReadOnlyList<ListeSecenegi<OsymOgretimTuru>> OgretimTurleri { get; } =
        [new("Normal", OsymOgretimTuru.Normal), new("İkinci öğretim", OsymOgretimTuru.IkinciOgretim), new("Diğer", OsymOgretimTuru.Diger)];

    public static IReadOnlyList<ListeSecenegi<OsymBursDurumu>> BursDurumlari { get; } =
        [new("Burssuz", OsymBursDurumu.Burssuz), new("Kısmi burslu", OsymBursDurumu.KismiBurslu), new("Burslu", OsymBursDurumu.Burslu)];

    // En fazla 4 + 5 basamak; virgül veya nokta ondalık ayracıdır, binlik ayracı ve üslü gösterim kabul edilmez.
    [GeneratedRegex(@"^[0-9]{1,4}([.,][0-9]{1,5})?$")]
    private static partial Regex PuanDeseni();

    public static (IReadOnlyList<OsymProgramPuani> Programlar, AktarimBildirimleri Bildirimler) Oku(byte[] icerik)
    {
        var b = new AktarimBildirimleri();
        AktarimSayfasi sayfa;
        try
        {
            using var okuyucu = new StreamReader(new MemoryStream(icerik), new UTF8Encoding(false, throwOnInvalidBytes: true));
            sayfa = CsvOkuyucu.Oku(Sayfa, okuyucu);
        }
        catch (DecoderFallbackException)
        {
            b.HataEkle(Sayfa, null, null, "Dosya UTF-8 kodlamasında değil. Excel'de “CSV UTF-8” olarak kaydedin.");
            return ([], b);
        }
        catch (FormatException hata)
        {
            b.HataEkle(Sayfa, null, null, hata.Message);
            return ([], b);
        }

        if (SutunlariBul(sayfa, b) is not { } sutun) return ([], b);

        var programlar = new List<OsymProgramPuani>();
        var kodlar = new HashSet<string>(TurkceKarsilastirma.Karsilastirici);
        foreach (var satir in sayfa.Satirlar.Where(s => !s.BosMu))
        {
            HucreDegeri Hucre(string ad) => satir.Hucre(sutun[ad]);
            HucreKonumu Konum(string ad) => new(Sayfa, satir.ExcelSatirNo, ad);

            var gecerli = HucreAyristirici.Metin(Hucre(Kod), Konum(Kod), b, zorunlu: true, KodEnUzun, out var kod);
            gecerli &= HucreAyristirici.Metin(Hucre(Universite), Konum(Universite), b, zorunlu: true, AdEnUzun, out var universite);
            gecerli &= HucreAyristirici.ListeDegeri(Hucre(UniversiteTuru), Konum(UniversiteTuru), b, zorunlu: true, UniversiteTurleri, out var universiteTuru);
            gecerli &= HucreAyristirici.Metin(Hucre(Birim), Konum(Birim), b, zorunlu: false, AdEnUzun, out var birim);
            gecerli &= HucreAyristirici.Metin(Hucre(Program), Konum(Program), b, zorunlu: true, AdEnUzun, out var program);
            gecerli &= HucreAyristirici.ListeDegeri(Hucre(PuanTuru), Konum(PuanTuru), b, zorunlu: true, PuanTurleri, out var puanTuru);
            gecerli &= HucreAyristirici.ListeDegeri(Hucre(OgretimTuru), Konum(OgretimTuru), b, zorunlu: true, OgretimTurleri, out var ogretimTuru);
            var vakif = universiteTuru == OsymUniversiteTuru.Vakif;
            gecerli &= HucreAyristirici.ListeDegeri(Hucre(Burs), Konum(Burs), b, zorunlu: vakif, BursDurumlari, out var burs);
            gecerli &= PuanCoz(Hucre(Puan), Konum(Puan), b, out var puan);

            if (burs is not null && universiteTuru is not null && !vakif)
            {
                b.HataEkle(Sayfa, satir.ExcelSatirNo, Burs, "Burs durumu yalnızca vakıf üniversitesinde girilir.");
                gecerli = false;
            }
            if (kod is not null && !kodlar.Add(kod))
            {
                b.HataEkle(Sayfa, satir.ExcelSatirNo, Kod, $"'{kod}' program kodu birden fazla satırda geçiyor.");
                gecerli = false;
            }
            if (!gecerli) continue;

            programlar.Add(new OsymProgramPuani
            {
                ProgramKodu = kod!, UniversiteAdi = universite!, UniversiteTuru = universiteTuru!.Value, BirimAdi = birim, ProgramAdi = program!,
                PuanTuru = puanTuru!.Value, OgretimTuru = ogretimTuru!.Value, BursDurumu = burs, EnKucukPuan = puan,
            });
        }

        if (programlar.Count == 0 && !b.HataVarMi) b.HataEkle(Sayfa, null, null, "Dosyada program satırı yok.");
        return b.HataVarMi ? ([], b) : (programlar, b);
    }

    private static Dictionary<string, int>? SutunlariBul(AktarimSayfasi sayfa, AktarimBildirimleri b)
    {
        var sutun = new Dictionary<string, int>();
        foreach (var ad in Sutunlar)
        {
            var yerler = Enumerable.Range(0, sayfa.Basliklar.Count).Where(i => TurkceKarsilastirma.AdEsit(sayfa.Basliklar[i], ad)).ToList();
            if (yerler.Count == 0) b.HataEkle(Sayfa, sayfa.BaslikSatirNo, ad, $"“{ad}” sütunu bulunamadı.");
            else if (yerler.Count > 1) b.HataEkle(Sayfa, sayfa.BaslikSatirNo, ad, $"“{ad}” sütunu birden fazla kez var.");
            else sutun[ad] = yerler[0];
        }
        foreach (var baslik in sayfa.Basliklar.Where(x => !string.IsNullOrWhiteSpace(x) && !Sutunlar.Any(s => TurkceKarsilastirma.AdEsit(s, x))))
            b.UyariEkle(Sayfa, sayfa.BaslikSatirNo, baslik, $"“{baslik.Trim()}” sütunu tanınmadı ve okunmadı.");
        return b.HataVarMi ? null : sutun;
    }

    // Boş puan "yerleşen yok" demektir ve geçerlidir; "Dolmadı" gibi metinler tahmin edilmez.
    private static bool PuanCoz(HucreDegeri hucre, HucreKonumu konum, AktarimBildirimleri b, out decimal? puan)
    {
        puan = null;
        if (hucre.BosMu) return true;
        var metin = TurkceKarsilastirma.Kirp(hucre.Metin);
        if (PuanDeseni().IsMatch(metin)
            && decimal.TryParse(metin.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var deger) && deger > 0)
        {
            puan = deger;
            return true;
        }
        b.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
            $"Puan sıfırdan büyük, en fazla {PuanOndalikBasamak} ondalık basamaklı bir sayı olmalıdır; puan yoksa hücreyi boş bırakın.");
        return false;
    }
}
