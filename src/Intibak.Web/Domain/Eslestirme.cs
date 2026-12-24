namespace Intibak.Web.Domain;

/// <summary>
/// Komisyonun bir eşleştirmesi (Yönerge Md. 13–14): öğrencinin bir veya birkaç transkript dersi (kaynak) ile başvurunun
/// müfredatındaki sıfır, bir veya iki bölüm dersi (hedef). Biçimler 1:1, 1:2, N:1 ve karşılığı olmayan ders (1:0);
/// biçim kuralları servis katmanında (<c>EslestirmeDogrulamasi</c>) denetlenir. Karar, komisyonun ara kararıdır; Fakülte
/// Yönetim Kurulu kararı değildir ve öğrenciye gösterilmez (Md. 16).
/// </summary>
public class Eslestirme
{
    public int Id { get; set; }

    public int BasvuruId { get; set; }

    public MuafiyetBasvurusu Basvuru { get; set; } = null!;

    /// <summary>Boşsa karar verilmemiştir; "Kararı tamamla" bütün satırlarda karar ister.</summary>
    public MuafiyetKarari? Karar { get; set; }

    /// <summary>Komisyon ekranındaki sıra.</summary>
    public int Sira { get; set; }

    public ICollection<EslestirmeKaynagi> Kaynaklar { get; set; } = new List<EslestirmeKaynagi>();

    public ICollection<EslestirmeHedefi> Hedefler { get; set; } = new List<EslestirmeHedefi>();
}

/// <summary>
/// Eşleştirmenin kaynak tarafı: öğrencinin muafiyet talep ettiği transkript dersi. <see cref="BasvuruId"/>, kaynağın ve
/// transkript dersinin eşleştirmeyle aynı başvuruya ait olmasını bileşik yabancı anahtarlarla veritabanında da korur.
/// </summary>
public class EslestirmeKaynagi
{
    public int EslestirmeId { get; set; }

    public Eslestirme Eslestirme { get; set; } = null!;

    public int BasvuruId { get; set; }

    public int TranskriptDersiId { get; set; }

    public TranskriptDersi TranskriptDersi { get; set; } = null!;
}

/// <summary>
/// Eşleştirmenin hedef tarafı: başvurunun bağlı olduğu müfredattaki bölüm dersi. <see cref="MufredatId"/>, dersin o
/// müfredata ve müfredatın başvurunun müfredatı olmasını bileşik yabancı anahtarlarla veritabanında da korur.
/// </summary>
public class EslestirmeHedefi
{
    public int EslestirmeId { get; set; }

    public Eslestirme Eslestirme { get; set; } = null!;

    public int BasvuruId { get; set; }

    public int MufredatId { get; set; }

    public int DersId { get; set; }

    public Ders Ders { get; set; } = null!;
}
