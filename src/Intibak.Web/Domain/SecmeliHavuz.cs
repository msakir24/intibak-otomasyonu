namespace Intibak.Web.Domain;

/// <summary>
/// Seçmeli ders havuzu (ör. "5. yarıyıl teknik seçmeli dersler"). Havuzdaki dersler <see cref="HavuzDersi"/>
/// ile bağlanır; hangi yarıyılda kaç ders seçileceği <see cref="HavuzSecimKurali"/> kayıtlarında tutulur.
/// </summary>
public class SecmeliHavuz
{
    public int Id { get; set; }

    public int MufredatId { get; set; }

    public Mufredat Mufredat { get; set; } = null!;

    /// <summary>Havuz kodu; müfredat içinde benzersizdir.</summary>
    public required string Kod { get; set; }

    public required string Ad { get; set; }

    public int HavuzTuruId { get; set; }

    public HavuzTuru HavuzTuru { get; set; } = null!;

    /// <summary>Havuzdaki dersler (çoktan çoğa bağlantı satırları).</summary>
    public ICollection<HavuzDersi> HavuzDersleri { get; set; } = new List<HavuzDersi>();

    /// <summary>Bu havuzdan hangi yarıyılda kaç ders seçileceğini belirten kurallar.</summary>
    public ICollection<HavuzSecimKurali> SecimKurallari { get; set; } = new List<HavuzSecimKurali>();
}
