namespace Intibak.Web.Domain;

/// <summary>
/// Ortak öğretim dili listesi (ör. Türkçe, İngilizce). Sabit bir enum değil tablodur; yeni dil kod değişmeden
/// eklenebilir. Müfredat dersleri ve ileride yaz okulunda karşı dersler bu listeyi kullanır (Yönerge Md. 17, 18, 27).
/// </summary>
public class OgretimDili
{
    public int Id { get; set; }

    public required string Ad { get; set; }

    /// <summary>Bu dilde verilen müfredat dersleri.</summary>
    public ICollection<Ders> Dersler { get; set; } = new List<Ders>();
}
