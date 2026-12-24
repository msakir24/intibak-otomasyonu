using System.Globalization;
using System.Text.RegularExpressions;
using Intibak.Web.Domain;
using UglyToad.PdfPig;

namespace Intibak.Web.Services.Belgeler;

/// <summary>Transkriptten okunan bir satır. Emin olunmayan alan <c>null</c> kalır ve öğrenci doldurur.</summary>
public sealed record TranskriptSatiri(string Kod, string Ad, decimal? Kredi, decimal? Akts, HarfNotu HarfNotu);

/// <summary>
/// PDF metninden ders satırı önerisi çıkarır (AŞ9.4, ilk sürüm). Beklenen satır: ders kodu, ders adı, sayılar ve harf notu.
/// Kredi/AKTS yalnızca başlık satırı sütun sırasını gösteriyorsa doldurulur; aksi halde boş bırakılır. Örnek gerçek
/// transkriptle ölçülmemiştir; sonuç yalnızca öneridir, kayıt öğrencinin onayıyla oluşur. Taranmış belge okunmaz.
/// </summary>
public static partial class TranskriptOkuyucu
{
    private const int EnFazlaSayfa = 15;
    private const int EnFazlaSatir = 100;

    [GeneratedRegex(@"^(?<kod>[A-ZÇĞİÖŞÜ]{2,6}[ -]?\d{2,4}[A-Z]?|\d{6,9})\s+(?<kalan>.+)$")]
    private static partial Regex SatirDeseni();

    [GeneratedRegex(@"^\d{1,3}([.,]\d{1,2})?$")]
    private static partial Regex SayiDeseni();

    public static IReadOnlyList<TranskriptSatiri> Oku(Stream icerik)
    {
        try
        {
            using var bellek = new MemoryStream();
            icerik.CopyTo(bellek);
            using var pdf = PdfDocument.Open(bellek.ToArray());
            var satirlar = new List<string>();
            for (var i = 1; i <= Math.Min(pdf.NumberOfPages, EnFazlaSayfa); i++)
            {
                // Aynı yükseklikteki sözcükler bir satırdır.
                satirlar.AddRange(pdf.GetPage(i).GetWords()
                    .GroupBy(s => (int)Math.Round(s.BoundingBox.Bottom / 3))
                    .OrderByDescending(g => g.Key)
                    .Select(g => string.Join(' ', g.OrderBy(s => s.BoundingBox.Left).Select(s => s.Text))));
            }
            return Ayristir(satirlar);
        }
        catch (Exception)
        {
            // Bozuk, şifreli veya PDF olmayan dosya: öneri yok, öğrenci elle girer.
            return [];
        }
    }

    public static IReadOnlyList<TranskriptSatiri> Ayristir(IEnumerable<string> satirlar)
    {
        // Belgede kısaltma ("FF") yazar; ekrandaki ad ("FF (başarısız)") değil.
        var notlar = Enum.GetValues<HarfNotu>().ToDictionary(h => h.ToString(), h => h, StringComparer.Ordinal);
        bool? krediOnce = null;
        var sonuc = new List<TranskriptSatiri>();
        var kodlar = new HashSet<string>(StringComparer.Ordinal);

        foreach (var ham in satirlar)
        {
            var satir = ham.Trim();
            if (SutunSirasi(satir) is { } sira) krediOnce = sira;

            var eslesme = SatirDeseni().Match(satir);
            if (!eslesme.Success) continue;
            var parcalar = eslesme.Groups["kalan"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var notYeri = Array.FindLastIndex(parcalar, notlar.ContainsKey);
            if (notYeri < 1) continue;

            // Ad, ilk sayıya veya nota kadar olan kısımdır. Sondaki "II" gibi ifadeler adda kalır.
            var adSonu = 0;
            while (adSonu < notYeri && !SayiDeseni().IsMatch(parcalar[adSonu])) adSonu++;
            var ad = string.Join(' ', parcalar[..adSonu]);
            if (ad.Length < 3) continue;

            var sayilar = parcalar.Skip(adSonu).Where(p => SayiDeseni().IsMatch(p))
                .Select(p => decimal.Parse(p.Replace(',', '.'), CultureInfo.InvariantCulture)).ToArray();
            decimal? kredi = null, akts = null;
            if (krediOnce is { } k && sayilar.Length >= 2)
            {
                (kredi, akts) = k ? (sayilar[^2], sayilar[^1]) : (sayilar[^1], sayilar[^2]);
            }

            var kod = eslesme.Groups["kod"].Value;
            if (!kodlar.Add(kod)) continue;
            sonuc.Add(new TranskriptSatiri(kod, ad, kredi, akts, notlar[parcalar[notYeri]]));
            if (sonuc.Count == EnFazlaSatir) break;
        }

        return sonuc;
    }

    /// <summary>Başlık satırında kredi AKTS'den önceyse <c>true</c>, sonraysa <c>false</c>, anlaşılmıyorsa <c>null</c>.</summary>
    private static bool? SutunSirasi(string satir)
    {
        var buyuk = satir.ToUpper(CultureInfo.GetCultureInfo("tr-TR"));
        var kredi = buyuk.IndexOf("KREDİ", StringComparison.Ordinal);
        var akts = buyuk.IndexOf("AKTS", StringComparison.Ordinal);
        return kredi >= 0 && akts >= 0 ? kredi < akts : null;
    }
}
