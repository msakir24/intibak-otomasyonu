using System.Globalization;
using System.Text.RegularExpressions;

namespace Intibak.Web.Services.YapayZeka;

/// <summary>
/// Ders içeriği metnini konulara böler (AŞ9.2). Metinde "Haftalık içerik" gibi bir başlık varsa yalnızca o bölüm
/// okunur (amaç ve öğrenim çıktıları konu değildir); yoksa metnin tamamı. Ayraçlar ölçümdekiyle aynıdır (virgül,
/// noktalı virgül, iki nokta, nokta) ve satır sonu; parantez içi, ondalık sayılar ve yaygın kısaltmalar bölünmez.
/// </summary>
public static partial class KonuAyirici
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly StringComparer Karsilastirici = StringComparer.Create(Turkce, ignoreCase: true);

    // Haftalık bölümü bitiren başlıklar.
    private static readonly HashSet<string> SonrakiBasliklar = new(Karsilastirici)
    {
        "Dersin amacı", "Dersin içeriği", "Ders öğrenim çıktıları", "Öğrenim çıktıları", "Ders kaynakları", "Kaynaklar",
        "Değerlendirme",
    };

    // Tek başına konu olmayan parçalar (sınav haftaları ve "Lab:" gibi etiketler).
    private static readonly HashSet<string> KonuOlmayanlar = new(Karsilastirici)
    {
        "Ara sınav", "Arasınav", "Vize", "Vize sınavı", "Final", "Final sınavı", "Yarıyıl sonu sınavı",
        "Dönem sonu sınavı", "Yıl sonu sınavı", "Genel sınav", "Midterm", "Midterm exam", "Final exam",
        "Lab", "Laboratuvar", "Uygulama",
    };

    // tr-TR karşılaştırmasında "I" küçüğü "ı"dır; İngilizce veya İ'siz yazılmış "FINAL", "MIDTERM", "VIZE" eşleşmez.
    // Dışlama kümesi bu yüzden harf kodu bazında (I ↔ i) da denetlenir.
    private static readonly HashSet<string> KonuOlmayanlarSirali = new(KonuOlmayanlar, StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> Kisaltmalar = new(Karsilastirici)
    {
        "vb", "vs", "vd", "ör", "örn", "bkz", "Dr", "Prof",
    };

    public static IReadOnlyList<string> Ayir(string metin)
    {
        var satirlar = metin.ReplaceLineEndings("\n").Split('\n');
        var baslik = Array.FindIndex(satirlar, HaftalikBaslikMi);
        var secilen = baslik < 0
            ? satirlar.AsEnumerable()
            : satirlar.Skip(baslik + 1).TakeWhile(s => !SonrakiBasliklar.Contains(s.Trim().TrimEnd(':').TrimEnd()));

        var konular = new List<string>();
        var gorulen = new HashSet<string>(Karsilastirici);
        foreach (var satir in secilen)
        {
            foreach (var parca in Bol(SatirBasiIsareti().Replace(satir, "")))
            {
                var konu = parca.Trim().Trim('-', '–', '•', '.', ' ');
                if (konu.Length < 2 || !konu.Any(char.IsLetter)) continue;
                if (KonuOlmayanlar.Contains(konu) || KonuOlmayanlarSirali.Contains(konu)) continue;
                if (gorulen.Add(konu)) konular.Add(konu);
            }
        }
        return konular;
    }

    private static bool HaftalikBaslikMi(string satir)
    {
        var s = satir.Trim().TrimEnd(':').TrimEnd();
        return s.Length <= 40 && s.StartsWith("Haftalık", ignoreCase: true, Turkce) && !s.Any(char.IsDigit);
    }

    private static IEnumerable<string> Bol(string satir)
    {
        var bas = 0;
        var derinlik = 0;
        for (var i = 0; i < satir.Length; i++)
        {
            var c = satir[i];
            if (c is '(' or '[') derinlik++;
            else if (c is ')' or ']') derinlik = Math.Max(0, derinlik - 1);
            if (derinlik > 0) continue;

            var ayrac = c switch
            {
                ';' or ':' or '?' or '!' => true,
                ',' => !(i > 0 && char.IsDigit(satir[i - 1]) && i + 1 < satir.Length && char.IsDigit(satir[i + 1])),
                '.' => CumleSonuMu(satir, i),
                _ => false,
            };
            if (!ayrac) continue;

            yield return satir[bas..i];
            bas = i + 1;
        }
        yield return satir[bas..];
    }

    // "3.5", "ASP.NET", "2. derece", "vb. yapılar" ve "J. von" bölünmez.
    private static bool CumleSonuMu(string satir, int i)
    {
        if (i + 1 < satir.Length && !char.IsWhiteSpace(satir[i + 1])) return false;
        if (i == 0 || i + 1 >= satir.Length) return true;
        if (char.IsDigit(satir[i - 1])) return false;
        var bas = i;
        while (bas > 0 && char.IsLetter(satir[bas - 1])) bas--;
        var sozcuk = satir[bas..i];
        return sozcuk.Length != 1 && !Kisaltmalar.Contains(sozcuk);
    }

    // "3. hafta:", "Hafta 3 -", "2)" ve madde imleri.
    [GeneratedRegex(@"^\s*(?:(?:\d{1,2}\s*[.)]?\s*hafta|hafta\s*\d{1,2})\s*[.):\-–]?\s*|\d{1,2}\s*[.)]\s+|[-•*·▪–]\s*)+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SatirBasiIsareti();
}
