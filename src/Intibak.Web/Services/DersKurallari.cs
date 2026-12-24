using System.Globalization;
using System.Text.RegularExpressions;
using Intibak.Web.Domain;

namespace Intibak.Web.Services;

/// <summary>Transkript derslerinin deterministik kuralları (Yönerge Md. 7); veritabanına bağlı değildir.</summary>
public static partial class DersKurallari
{
    public const int KodEnUzun = 20;
    public const int AdEnUzun = 200;
    public const decimal KrediAktsEnCok = 999.99m;

    /// <summary>Bir başvurudaki en fazla ders sayısı.</summary>
    public const int EnFazlaDersSayisi = 80;

    public static IReadOnlyList<(HarfNotu Deger, string Ad)> HarfNotlari { get; } =
    [
        (HarfNotu.AA, "AA"),
        (HarfNotu.BA, "BA"),
        (HarfNotu.BB, "BB"),
        (HarfNotu.CB, "CB"),
        (HarfNotu.CC, "CC"),
        (HarfNotu.DC, "DC (şartlı geçiş)"),
        (HarfNotu.FF, "FF (başarısız)"),
        (HarfNotu.F, "F (devamsız, başarısız)"),
        (HarfNotu.NotsuzBasarili, "Notsuz başarılı (Geçti)"),
    ];

    public static string Ad(HarfNotu not) => HarfNotlari.First(h => h.Deger == not).Ad;

    /// <summary>FF ve F başarısızdır; DC şartlı geçiştir. Muafiyet uygunluğuna komisyon karar verir.</summary>
    public static bool BasarisizMi(HarfNotu not) => not is HarfNotu.FF or HarfNotu.F;

    // Yalnızca ASCII rakamlar ve tek bir ondalık ayracı (virgül veya nokta), en fazla 2 ondalık basamak.
    [GeneratedRegex(@"^[0-9]{1,3}([.,][0-9]{1,2})?$")]
    private static partial Regex KrediDeseni();

    /// <summary>
    /// Kredi veya AKTS metnini ayrıştırır: 0 ile 999,99 arası, en fazla 2 ondalık; virgül ve nokta kabul edilir,
    /// yuvarlama yapılmaz. Boş metin için (null, null) döner; zorunluluk çağıranın kuralıdır.
    /// </summary>
    public static (decimal? Deger, string? Hata) KrediAktsCoz(string? metin)
    {
        if (string.IsNullOrWhiteSpace(metin)) return (null, null);
        var s = metin.Trim();
        if (!KrediDeseni().IsMatch(s))
        {
            return (null, "0 ile 999,99 arasında, en fazla 2 ondalık basamaklı bir sayı girin (ör. 3 veya 4,5).");
        }
        return (decimal.Parse(s.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture), null);
    }

    /// <summary>R8 (SÜ-Y Md. 8/3): AKTS yoksa haftalık ders saati gerekir. Ders formu ve gönderim kontrolü bunu kullanır.</summary>
    public static bool AktsVeyaSaatVar(decimal? akts, byte? haftalikSaat) => akts is not null || haftalikSaat is not null;

    public const string SaatGerekliHatasi = "Transkriptte AKTS yazmıyorsa haftalık ders saatini girin.";

    // Yalnızca ASCII rakamlar; baştaki sıfırlar dahil en fazla 3 basamak, değer 1–255 (tinyint).
    [GeneratedRegex(@"^[0-9]{1,3}$")]
    private static partial Regex SaatDeseni();

    /// <summary>
    /// Haftalık ders saatini ayrıştırır: 1 ile 255 arası tam sayı. 0, negatif, ondalıklı ve sayı olmayan değerler reddedilir.
    /// Boş metin için (null, null) döner; zorunluluk <see cref="AktsVeyaSaatVar"/> ile denetlenir.
    /// </summary>
    public static (byte? Deger, string? Hata) HaftalikSaatCoz(string? metin)
    {
        if (string.IsNullOrWhiteSpace(metin)) return (null, null);
        var s = metin.Trim();
        if (!SaatDeseni().IsMatch(s) || int.Parse(s, CultureInfo.InvariantCulture) is < 1 or > byte.MaxValue)
        {
            return (null, "1 ile 255 arasında bir tam sayı girin (ör. 3).");
        }
        return ((byte)int.Parse(s, CultureInfo.InvariantCulture), null);
    }

    /// <summary>Gösterim: 3 → "3", 4.5 → "4,5".</summary>
    public static string Yaz(decimal deger) => deger.ToString("0.##", CultureInfo.GetCultureInfo("tr-TR"));
}
