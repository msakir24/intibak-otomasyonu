using Intibak.Web.Domain;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>Oturum açan kullanıcının çalışacağı alan. <see cref="Yok"/>: bu hesapla açılacak ekran yoktur.</summary>
public enum KullaniciAlani
{
    Yok,
    Ogrenci,
    Bolum,

    /// <summary>Sistem yöneticisi: personel hesap ekranı (<c>Areas/Yonetim</c>).</summary>
    Yonetim,
}

/// <summary>
/// Girişten sonra kullanıcının nereye gideceği. Tek giriş ekranı vardır; alan, sunucudaki Identity rollerinden belirlenir
/// (istemciden gelen hiçbir değer kullanılmaz). Veritabanına bağlı değildir.
/// </summary>
public static class GirisYonlendirmesi
{
    public const string OgrenciYolu = "/Ogrenci";
    public const string BolumYolu = "/Bolum";
    public const string YonetimYolu = "/Yonetim";

    /// <summary>
    /// Rollerden alan. Hesap tek role sahip olmalıdır (<see cref="PersonelHesapKurallari.RollerTutarliMi"/>); öğrenci
    /// öğrenci alanına, komisyon üyesi, komisyon başkanı ve bölüm başkanı bölüm paneline, sistem yöneticisi yönetim
    /// alanına (personel hesapları) gider. Rolsüz veya rolleri çelişen hesap giriş yapamaz.
    /// </summary>
    public static KullaniciAlani Alan(IEnumerable<string> roller)
    {
        var liste = roller.ToList();
        if (!PersonelHesapKurallari.RollerTutarliMi(liste)) return KullaniciAlani.Yok;
        return liste[0] switch
        {
            Roller.Ogrenci => KullaniciAlani.Ogrenci,
            Roller.KomisyonUyesi or Roller.KomisyonBaskani or Roller.BolumBaskani => KullaniciAlani.Bolum,
            Roller.SistemYoneticisi => KullaniciAlani.Yonetim,
            _ => KullaniciAlani.Yok,
        };
    }

    /// <summary>
    /// Dönüş adresi kullanıcının kendi alanında mı? Başka alana (ör. öğrenci hesabıyla bölüm paneline) dönülmez; kullanıcı
    /// kendi ana sayfasına gider. Adresin uygulama içi olduğu ayrıca <c>Url.IsLocalUrl</c> ile denetlenir.
    /// </summary>
    public static bool AlanaAitMi(string? donusAdresi, KullaniciAlani alan)
    {
        if (string.IsNullOrEmpty(donusAdresi) || alan == KullaniciAlani.Yok) return false;

        var yol = donusAdresi.StartsWith("~/", StringComparison.Ordinal) ? donusAdresi[1..] : donusAdresi;
        var son = yol.IndexOfAny(['?', '#']);
        if (son >= 0) yol = yol[..son];

        var kok = alan switch
        {
            KullaniciAlani.Ogrenci => OgrenciYolu,
            KullaniciAlani.Yonetim => YonetimYolu,
            _ => BolumYolu,
        };
        return yol.StartsWith(kok, StringComparison.OrdinalIgnoreCase)
               && (yol.Length == kok.Length || yol[kok.Length] == '/');
    }
}
