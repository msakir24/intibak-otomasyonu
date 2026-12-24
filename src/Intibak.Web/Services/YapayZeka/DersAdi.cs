using System.Globalization;
using System.Text.RegularExpressions;

namespace Intibak.Web.Services.YapayZeka;

/// <summary>
/// Ders adını gömmeden önceki biçime getirir (AŞ9.3). Müfredat ve transkriptlerde adlar çoğunlukla BÜYÜK HARF yazılır;
/// model büyük harfli adları belirgin biçimde kötü sıraladığı için (docs/AS9-Yapay-Zeka-Plani.md §8) sözcükler baş harfi
/// büyük yazıma çevrilir. Yalnızca modele giden metin değişir; ekranda ad kayıttaki gibi görünür.
/// </summary>
public static partial class DersAdi
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="yabanciDil">
    /// Ders yabancı dilde alındı; adında Türkçe'ye özgü harf yoksa "I" → "i" çevrilir ("DISCRETE" → "Discrete").
    /// </param>
    public static string ModelMetni(string ad, bool yabanciDil = false)
    {
        var harfler = ad.Where(char.IsLetter).ToList();
        // Karışık yazılmış ad olduğu gibi kalır; "Web API Geliştirme" gibi adlardaki kısaltma bozulmaz.
        if (harfler.Count(char.IsUpper) * 2 <= harfler.Count) return ad;

        var kultur = yabanciDil && !ad.Any(c => "İŞĞÇÖÜ".Contains(c)) ? CultureInfo.InvariantCulture : Turkce;
        return Sozcuk().Replace(ad, m => RomenRakami().IsMatch(m.Value) ? m.Value
            : m.Value == "VE" ? "ve"
            : m.Value[0] + m.Value[1..].ToLower(kultur));
    }

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Sozcuk();

    [GeneratedRegex("^(?:I{1,3}|IV|VI{0,3})$")]
    private static partial Regex RomenRakami();
}
