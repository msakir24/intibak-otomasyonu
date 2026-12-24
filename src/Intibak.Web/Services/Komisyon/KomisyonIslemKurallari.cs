using Intibak.Web.Domain;
using Intibak.Web.Services.Panel;

namespace Intibak.Web.Services.Komisyon;

/// <summary>
/// Bir komisyon işleminin başvuru düzeyindeki ön koşulları (B6.4). Veritabanına bağlı değildir; <see cref="KomisyonIslemi"/>
/// bunu işlemin transaction'ı içinde, başvurunun güncel durumuyla çalıştırır.
/// </summary>
public static class KomisyonIslemKurallari
{
    public const int KomisyonNotuEnUzun = 2000;

    public const string Bulunamadi = "Başvuru bulunamadı.";
    public const string ArsivDonemi = "Arşiv dönemindeki başvurular yalnızca görüntülenebilir.";

    public const string MufredatYok = "Başvuru bir müfredata bağlı değil; değerlendirme yapılamaz.";

    public const string Cakisma =
        "Başvuru siz incelerken başka bir komisyon üyesi tarafından değiştirildi; sayfayı yenileyip yeniden deneyin.";

    /// <summary>
    /// İşlemi engelleyen durumlar; engel yoksa boş liste. Taslak personele hiç görünmez (B6 kararı 1), bu yüzden
    /// "bulunamadı" döner. Hangi durumlarda yapılabileceği işleme göre verilir (ör. eşleştirme: Yeni ve İnceleniyor;
    /// kararı yeniden açma: Karar hazır).
    /// </summary>
    public static IReadOnlyList<string> Engeller(BasvuruDurumu durum, int? mufredatId, Func<BasvuruDurumu, bool> durumUygunMu)
    {
        if (durum == BasvuruDurumu.Taslak) return [Bulunamadi];

        var engeller = new List<string>();
        if (!durumUygunMu(durum))
        {
            engeller.Add($"“{BasvuruPaneliGorunumu.DurumAdi(durum)}” durumundaki başvuruda bu işlem yapılmaz.");
        }
        if (mufredatId is null) engeller.Add(MufredatYok);
        return engeller;
    }

    /// <summary>Bir üyenin ilk işlemiyle "Yeni" başvuru "İnceleniyor" olur (Md. 12); diğer durumlar değişmez.</summary>
    public static BasvuruDurumu IlkIslemSonrasi(BasvuruDurumu durum) =>
        durum == BasvuruDurumu.Yeni ? BasvuruDurumu.Inceleniyor : durum;
}
