namespace Intibak.Web.Domain;

/// <summary>
/// Bölümün müfredatı (Yönerge Md. 27, 30). Sistem tek güncel müfredatla çalışır: aynı anda yalnızca bir kayıt
/// <see cref="Gecerli"/> olabilir. Yeni müfredat yüklendiğinde eskisi silinmez, geçersiz yapılır.
/// </summary>
public class Mufredat
{
    public int Id { get; set; }

    public required string Ad { get; set; }

    public bool Gecerli { get; set; }

    /// <summary>
    /// Programın toplam AKTS'si; %50 muafiyet sınırı bundan hesaplanır (Md. 14). Bölüm başkanı girer; ders toplamından
    /// türetilmez (seçmeliler yuvalarla gelir). Boşsa komisyon kararı tamamlanamaz.
    /// </summary>
    public decimal? ProgramAkts { get; set; }

    /// <summary>Kaydın oluşturulduğu an (UTC).</summary>
    public DateTime OlusturulmaZamani { get; set; }

    /// <summary>Bu müfredattaki dersler (zorunlu, ortak zorunlu ve seçmeli).</summary>
    public ICollection<Ders> Dersler { get; set; } = new List<Ders>();

    /// <summary>Bu müfredattaki seçmeli ders havuzları.</summary>
    public ICollection<SecmeliHavuz> SecmeliHavuzlar { get; set; } = new List<SecmeliHavuz>();
}
