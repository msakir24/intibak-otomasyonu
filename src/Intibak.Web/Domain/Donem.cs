namespace Intibak.Web.Domain;

/// <summary>
/// Muafiyet başvurularının dönemi (Yönerge Md. 6): akademik yılın Güz veya Bahar dönemi. Akademik yıl başladığı takvim
/// yılıyla tutulur (2026 = 2026–2027). Kayıtlar başvuru gönderilirken gerektiğinde oluşturulur.
/// </summary>
public class Donem
{
    public int Id { get; set; }

    /// <summary>Akademik yılın başladığı takvim yılı (2026–2027 için 2026).</summary>
    public short AkademikYil { get; set; }

    public DonemTuru Tur { get; set; }

    public ICollection<MuafiyetBasvurusu> Basvurular { get; set; } = new List<MuafiyetBasvurusu>();
}

public enum DonemTuru : byte
{
    Guz = 1,
    Bahar = 2
}
