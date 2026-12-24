using System.Globalization;
using System.Text.RegularExpressions;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Web.Services;

/// <summary>Bir müfredatı etkinleştirmeden önce zorunlu olan akademik ve veri bütünlüğü kontrolleri.</summary>
public static partial class MufredatAktiflestirmeKurallari
{
    // Yalnızca ASCII rakamlar ve tek bir virgül/nokta ayracı. Binlik ayracı, işaret, bilimsel gösterim ve boşluk reddedilir:
    // tr-TR model bağlayıcısı "240.5" metnini sessizce 2405 yapabileceğinden form değeri bu desenle ayrıştırılır.
    [GeneratedRegex(@"^[0-9]+([.,][0-9]+)?$")]
    private static partial Regex AktsDeseni();

    /// <summary>
    /// Form alanındaki program AKTS metnini kültürden bağımsız ayrıştırır. Biçim geçersizse false döner; değer aralığı
    /// (sıfır, üst sınır, ondalık basamak) <see cref="Eksikler"/> tarafından denetlenir.
    /// </summary>
    public static bool AktsAyristir(string? metin, out decimal akts)
    {
        akts = 0;
        var kirpik = metin?.Trim();
        if (string.IsNullOrEmpty(kirpik) || kirpik.Length > 12 || !AktsDeseni().IsMatch(kirpik))
            return false;
        return decimal.TryParse(kirpik.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out akts);
    }

    public static IReadOnlyList<string> Eksikler(
        int mufredatId,
        decimal programAkts,
        MufredatDenetimRaporu? rapor)
    {
        var eksikler = new List<string>();

        if (mufredatId <= 0)
            eksikler.Add("Müfredat kimliği sıfırdan büyük olmalıdır.");
        if (programAkts <= 0)
            eksikler.Add("Program AKTS değeri sıfırdan büyük olmalıdır.");
        else if (programAkts > 999.99m || programAkts != decimal.Round(programAkts, 2))
            eksikler.Add("Program AKTS değeri en fazla 999,99 olabilir ve iki ondalık basamağı aşamaz.");
        eksikler.AddRange(RaporEksikleri(mufredatId, rapor));

        return eksikler;
    }

    /// <summary>Yalnızca denetim raporundan doğan engeller (program AKTS değerinden bağımsız).</summary>
    public static IReadOnlyList<string> RaporEksikleri(int mufredatId, MufredatDenetimRaporu? rapor)
    {
        var eksikler = new List<string>();

        if (rapor is null)
            eksikler.Add("Belirtilen kimlikle kayıtlı müfredat bulunamadı.");
        else
        {
            if (rapor.MufredatId != mufredatId)
                eksikler.Add("Denetim raporu belirtilen müfredata ait değil.");
            if (rapor.Gecerli)
                eksikler.Add("Müfredat zaten geçerli.");
            if (!rapor.Tutarli)
                eksikler.Add("Müfredat veri bütünlüğü denetiminden geçemedi.");
            if (rapor.Ders == 0)
                eksikler.Add("Müfredatta en az bir ders bulunmalıdır.");
        }

        return eksikler;
    }

    /// <summary>Veri bütünlüğü denetiminin başarısız olduğu kalemler (yalnızca sıfırdan büyük olanlar).</summary>
    public static IReadOnlyList<string> TutarsizlikAyrintilari(MufredatDenetimRaporu rapor)
    {
        var ayrintilar = new List<string>();
        if (rapor.TekrarlananKod > 0)
            ayrintilar.Add($"Tekrarlanan ders kodu: {rapor.TekrarlananKod}");
        if (rapor.HavuzsuzSecmeli > 0)
            ayrintilar.Add($"Havuza bağlı olmayan seçmeli ders: {rapor.HavuzsuzSecmeli}");
        if (rapor.HavuzdakiZorunlu > 0)
            ayrintilar.Add($"Seçmeli olmadığı hâlde havuza bağlanmış ders: {rapor.HavuzdakiZorunlu}");
        if (rapor.YariyilAraligiDisinda > 0)
            ayrintilar.Add($"Yarıyıl aralığı dışında kalan ders: {rapor.YariyilAraligiDisinda}");
        return ayrintilar;
    }
}
