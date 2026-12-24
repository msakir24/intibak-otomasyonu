using System.Globalization;
using Intibak.Web.Domain;

namespace Intibak.Web.Services;

/// <summary>Başvurunun deterministik kuralları; veritabanına bağlı değildir, testler doğrudan çağırır.</summary>
public static class BasvuruKurallari
{
    public const int UniversiteEnUzun = 200;
    public const int FakulteProgramEnUzun = 200;
    public const int GerekceEnUzun = 1000;

    /// <summary>
    /// Dönem, başvurunun bölüme geldiği tarihten belirlenir (Yönerge Md. 6): Ağustos–Ocak Güz, Şubat–Temmuz Bahar.
    /// Ocak, bir önceki yıl başlayan akademik yılın Güz dönemine; Şubat–Temmuz aynı akademik yılın Baharına aittir.
    /// </summary>
    public static (short AkademikYil, DonemTuru Tur) DonemBelirle(DateOnly gelisTarihi) => gelisTarihi.Month switch
    {
        >= 8 => ((short)gelisTarihi.Year, DonemTuru.Guz),
        1 => ((short)(gelisTarihi.Year - 1), DonemTuru.Guz),
        _ => ((short)(gelisTarihi.Year - 1), DonemTuru.Bahar),
    };

    /// <summary>Yalnızca güncel dönem işleme açıktır (Yönerge Md. 6).</summary>
    public static bool GuncelDonemMi(Donem? donem, DateOnly bugun) =>
        donem is not null && (donem.AkademikYil, donem.Tur) == DonemBelirle(bugun);

    /// <summary>Örn. "2026–2027 Güz".</summary>
    public static string DonemAdi(short akademikYil, DonemTuru tur) =>
        $"{akademikYil}–{akademikYil + 1} {(tur == DonemTuru.Guz ? "Güz" : "Bahar")}";

    /// <summary>Muafiyet başvurusu numarası: M-YYYY-NNNNN (yıl içinde sıra, 1'den başlar).</summary>
    public static string BasvuruNo(int yil, int sira)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(yil, 1000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(yil, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(sira, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sira, 99_999);
        return string.Create(CultureInfo.InvariantCulture, $"M-{yil}-{sira:D5}");
    }

    /// <summary>O yılın numaralarının öneki; "en büyük numara" sorgusunda kullanılır.</summary>
    public static string BasvuruNoOneki(int yil) => string.Create(CultureInfo.InvariantCulture, $"M-{yil}-");

    /// <summary>Numaradaki sıra; biçime uymayan numarada null.</summary>
    public static int? BasvuruNoSirasi(string? basvuruNo) =>
        basvuruNo is { Length: 12 } && basvuruNo.StartsWith("M-", StringComparison.Ordinal) && basvuruNo[6] == '-'
        && int.TryParse(basvuruNo.AsSpan(7), NumberStyles.None, CultureInfo.InvariantCulture, out var sira)
            ? sira
            : null;

    /// <summary>Öğrenciye gösterilen durum. Komisyonun iç aşamaları öğrenciye ayrıntılı gösterilmez (Md. 16).</summary>
    public static string OgrenciyeDurum(BasvuruDurumu durum) =>
        durum == BasvuruDurumu.Taslak ? "Taslak" : "Gönderildi, değerlendiriliyor";

    /// <summary>Başvuruda düzenleme ve silme yalnızca taslakta yapılabilir.</summary>
    public static bool DegistirilebilirMi(BasvuruDurumu durum) => durum == BasvuruDurumu.Taslak;
}
