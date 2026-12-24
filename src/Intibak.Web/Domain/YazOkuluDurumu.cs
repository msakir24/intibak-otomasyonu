namespace Intibak.Web.Domain;

/// <summary>
/// Dersin belirli bir yıl bölümde yaz okulunda açılıp açılmadığı (Yönerge Md. 27, 18).
/// Yalnızca iki değer saklanır. O yıl için kayıt yoksa durum "Belirtilmedi" olarak yorumlanır;
/// bu yüzden enum'da ayrı bir "Belirtilmedi" üyesi yoktur. Sayısal değerler değiştirilmez.
/// </summary>
public enum YazOkuluDurumu : byte
{
    Aciliyor = 1,
    Acilmiyor = 2
}
