namespace Intibak.Web.Domain;

/// <summary>
/// Yaz okulu ders kartı (Yönerge Md. 17, 30): bir bölüm dersi ile başka üniversitede alınmak istenen karşılığı.
/// Bölüm dersinin ve karşı programın değerleri kopyalanır; müfredat veya ÖSYM tablosu değişse de kart aynı kalır.
/// </summary>
public class YazOkuluDersKarti
{
    public int Id { get; set; }

    public int BasvuruId { get; set; }

    public YazOkuluBasvurusu Basvuru { get; set; } = null!;

    public int Sira { get; set; }

    // ---- Bölüm dersi (müfredattan seçilir; diğer alanlar otomatik kopyalanır) ----

    public int DersId { get; set; }

    public Ders Ders { get; set; } = null!;

    public required string DersKodu { get; set; }

    public required string DersAdi { get; set; }

    public decimal DersKredisi { get; set; }

    public decimal DersAktsi { get; set; }

    public int DersOgretimDiliId { get; set; }

    public OgretimDili DersOgretimDili { get; set; } = null!;

    public byte? DersYariyili { get; set; }

    public YazOkuluDersDurumu DersDurumu { get; set; }

    /// <summary>Dersin mevcut harf notu; daha önce alınmamış derste boştur.</summary>
    public HarfNotu? MevcutNot { get; set; }

    // ---- Karşı üniversite ve program ----

    /// <summary>ÖSYM listesinden seçilen program; elle girişte boştur.</summary>
    public int? OsymProgramPuaniId { get; set; }

    public OsymProgramPuani? OsymProgramPuani { get; set; }

    public required string KarsiUniversite { get; set; }

    public required string KarsiProgram { get; set; }

    /// <summary>Program listede bulunamadı, öğrenci elle girdi (Md. 17). Taban puanı olmaz (Karar Y-3, geçici).</summary>
    public bool OgrenciBeyani { get; set; }

    public decimal? KarsiTabanPuani { get; set; }

    public short? KarsiPuanKaynakYili { get; set; }

    public TabanPuanKaynagi KarsiPuanKaynagi { get; set; } = TabanPuanKaynagi.Yok;

    // ---- Karşı ders ----

    public required string KarsiDersKodu { get; set; }

    public required string KarsiDersAdi { get; set; }

    /// <summary>Karşı üniversitedeki yerel kredi. AKTS ile karıştırılmaz (Md. 18).</summary>
    public decimal YerelKredi { get; set; }

    /// <summary>Karşı üniversite AKTS vermiyorsa boştur; yük sınırı o zaman "kontrol edilemedi" olabilir (Karar K-02).</summary>
    public decimal? KarsiAkts { get; set; }

    public int KarsiOgretimDiliId { get; set; }

    public OgretimDili KarsiOgretimDili { get; set; } = null!;

    public DateOnly YazOkuluBaslangic { get; set; }

    public DateOnly YazOkuluBitis { get; set; }

    public string? TakvimBaglantisi { get; set; }

    public string? IcerikBaglantisi { get; set; }

    public int? IcerikBelgeId { get; set; }

    public YazOkuluBelgesi? IcerikBelge { get; set; }

    // ---- Komisyon görüşü (Md. 19) ----

    public YazOkuluGorusu? Gorus { get; set; }

    /// <summary>"Uygun değil" görüşünde zorunludur; yayında öğrenciye iletilir.</summary>
    public string? Gerekce { get; set; }

    /// <summary>Komisyon içerik eşdeğerliğini değerlendirdiğini işaretledi (R-Y Md. 10/2, Karar Y-16, geçici).</summary>
    public bool IcerikEsdegerligiDegerlendirildi { get; set; }

    public string? GorusGirenKullaniciId { get; set; }

    public DateTime? GorusZamani { get; set; }
}

/// <summary>Dersin öğrenci açısından durumu (Md. 17). Sayısal saklanır; değerler değiştirilmez.</summary>
public enum YazOkuluDersDurumu : byte
{
    BasarisizDers = 1,
    NotYukseltme = 2,
    DahaOnceAlinmamis = 3,
}

/// <summary>Komisyonun ders kartı görüşü (Md. 19). İzin veya kesin ret değildir (Md. 21).</summary>
public enum YazOkuluGorusu : byte
{
    Uygun = 1,
    UygunDegil = 2,
}

/// <summary>Karşı programın taban puanının nereden geldiği.</summary>
public enum TabanPuanKaynagi : byte
{
    Yok = 1,
    OgrencininYili = 2,

    /// <summary>Öğrencinin yılında karşı programın puanı yoktu; yüklü en son yılın puanı kullanıldı (Md. 26).</summary>
    EnSonYil = 3,
}
