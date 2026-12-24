namespace Intibak.Web.Domain;

/// <summary>
/// Seçmeli havuz türü (başlangıçta Teknik ve Sosyal). Tablo olarak tutulur; yeni tür kod değişmeden eklenebilir.
/// </summary>
public class HavuzTuru
{
    public int Id { get; set; }

    public required string Ad { get; set; }

    /// <summary>Bu türdeki seçmeli havuzlar.</summary>
    public ICollection<SecmeliHavuz> SecmeliHavuzlar { get; set; } = new List<SecmeliHavuz>();
}
