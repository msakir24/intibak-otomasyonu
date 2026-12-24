namespace Intibak.Web.Domain;

/// <summary>
/// Öğrencinin transkriptindeki bir ders (Yönerge Md. 7). Yapay zekâ kapalıyken öğrenci elle girer (kullanıcı kararı,
/// 29.10.2026); yapay zekâ açılınca okunan dersler öneri olarak doldurulur ve öğrenci yine kontrol eder.
/// </summary>
public class TranskriptDersi
{
    public int Id { get; set; }

    public int BasvuruId { get; set; }

    public MuafiyetBasvurusu Basvuru { get; set; } = null!;

    /// <summary>Karşı üniversitedeki ders kodu; yazıldığı gibi (kırpılmış) saklanır.</summary>
    public required string Kod { get; set; }

    public required string Ad { get; set; }

    public decimal Kredi { get; set; }

    /// <summary>Transkriptte AKTS yazmıyorsa boştur; komisyona işaretli gösterilir.</summary>
    public decimal? Akts { get; set; }

    /// <summary>
    /// Haftalık ders saati (tam sayı, en az 1). Transkriptte AKTS yoksa girilir; AKTS'si olmayan derslerin muafiyetinde
    /// karşılaştırma bununla yapılır (SÜ-Y Md. 8/3, R8). AKTS varsa boş bırakılabilir.
    /// </summary>
    public byte? HaftalikSaat { get; set; }

    public HarfNotu HarfNotu { get; set; }

    /// <summary>Ders yabancı dilde alındıysa onaylı Türkçe içerik gerekir (Md. 9, Md. 6/4).</summary>
    public bool YabanciDil { get; set; }

    /// <summary>Dersin içeriğinin bulunduğu yüklenmiş belge (Md. 8); öğrenci seçer.</summary>
    public int? IcerikBelgeId { get; set; }

    public Belge? IcerikBelge { get; set; }

    /// <summary>"Yalnızca seçtiğim dersler" talebinde öğrencinin bu dersi işaretleyip işaretlemediği.</summary>
    public bool MuafiyetIsteniyor { get; set; }

    /// <summary>Transkriptteki sıra (girilme sırası).</summary>
    public int Sira { get; set; }
}

/// <summary>
/// Karşı üniversitede alınan harf notu (kullanıcı kararı, 29.10.2026). Sayısal saklanır; değerler değiştirilmez,
/// yeni not ancak sona eklenir.
/// </summary>
public enum HarfNotu : byte
{
    AA = 1,
    BA = 2,
    BB = 3,
    CB = 4,
    CC = 5,

    /// <summary>Şartlı geçiş.</summary>
    DC = 6,

    /// <summary>Başarısız.</summary>
    FF = 7,

    /// <summary>Devamsızlıktan başarısız.</summary>
    F = 8,

    /// <summary>Notsuz başarılı ("Geçti/Başarılı"); muafiyetinde (M) harf notu girilir, ortalamaya dâhil edilmez (SÜ-Y Md. 8/8).</summary>
    NotsuzBasarili = 9,
}
