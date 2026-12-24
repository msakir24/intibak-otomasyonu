namespace Intibak.Web.Domain;

/// <summary>
/// Dersin belirli bir yaz döneminde (yıl) bölümde yaz okulunda açılıp açılmadığı (Yönerge Md. 6, 18, 27).
/// Ders ve yıl çifti benzersizdir. O yıl için kayıt yoksa durum "Belirtilmedi" olarak yorumlanır.
/// </summary>
public class DersYazOkuluDurumu
{
    public int Id { get; set; }

    public int DersId { get; set; }

    public Ders Ders { get; set; } = null!;

    /// <summary>Yaz döneminin yılı (yaz dönemleri yılla adlandırılır, ör. 2027).</summary>
    public short Yil { get; set; }

    public YazOkuluDurumu Durum { get; set; }
}
