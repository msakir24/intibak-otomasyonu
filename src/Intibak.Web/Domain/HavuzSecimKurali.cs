namespace Intibak.Web.Domain;

/// <summary>
/// Bir havuzdan belirli bir yarıyılda kaç ders seçileceği. İntibak tablosunda seçmeli "yuva" satırlarının
/// yerini ve sayısını da verir.
/// </summary>
public class HavuzSecimKurali
{
    public int Id { get; set; }

    public int SecmeliHavuzId { get; set; }

    public SecmeliHavuz SecmeliHavuz { get; set; } = null!;

    public byte Yariyil { get; set; }

    /// <summary>Bu yarıyılda havuzdan seçilecek ders sayısı (en az 1).</summary>
    public byte SecimSayisi { get; set; }

    /// <summary>
    /// Resmî müfredattaki yuva satırında yazan kredi (ör. "teknik seçmeli ders, 3 kredi"); varsa.
    /// Anlamı (eşit mi, en az mı) resmî kural doğrulanana kadar kesin değildir; hiçbir hesaplamada kullanılmaz.
    /// </summary>
    public decimal? YuvaKredisi { get; set; }

    /// <summary>
    /// Resmî müfredattaki yuva satırında yazan AKTS; varsa. <see cref="YuvaKredisi"/> ile aynı sınırlama geçerlidir:
    /// resmî kural doğrulanana kadar hiçbir hesaplamada kullanılmaz.
    /// </summary>
    public decimal? YuvaAkts { get; set; }

    /// <summary>Yarıyıl içindeki sıra (intibak tablosu düzeni).</summary>
    public int Sira { get; set; }
}
