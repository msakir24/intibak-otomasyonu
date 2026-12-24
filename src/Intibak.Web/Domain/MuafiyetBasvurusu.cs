namespace Intibak.Web.Domain;

/// <summary>
/// Ders muafiyeti başvurusu (Yönerge Md. 10). Öğrenci taslağı adım adım doldurur ve kaldığı yerden sürdürür; öğrenci
/// eğitim süresince bir kez başvurabilir (her öğrencinin en fazla bir başvurusu vardır). Gönderilmemiş taslak silinebilir,
/// gönderilmiş başvuru silinemez. Durumlar iş akışını gösterir; Fakülte Yönetim Kurulu kararı değildir (Md. 12).
/// </summary>
public class MuafiyetBasvurusu : IOgrenciKaydi
{
    public int Id { get; set; }

    /// <summary>M-YYYY-NNNNN; taslak açılırken verilir, sonra değişmez (kullanıcı kararı, 29.10.2026).</summary>
    public required string BasvuruNo { get; set; }

    public required string OgrenciKullaniciId { get; set; }

    public Kullanici Ogrenci { get; set; } = null!;

    public BasvuruDurumu Durum { get; set; } = BasvuruDurumu.Taslak;


    public int? GelenYaziId { get; set; }
    public GelenYazi? GelenYazi { get; set; }
    public int? UstYaziId { get; set; }

    /// <summary>Gönderimde, gönderim tarihine göre atanır; komisyon düzeltebilir (kullanıcı kararı, 29.10.2026). Taslakta boştur.</summary>
    public int? DonemId { get; set; }

    public Donem? Donem { get; set; }

    // ---- 1. adım: kayıt bilgileri ----

    public string? GeldigiUniversite { get; set; }

    public string? GeldigiFakulteProgram { get; set; }

    /// <summary>Kayıt şekli = profildeki giriş türü; gönderimde profilden kopyalanır, taslakta profilden okunur.</summary>
    public GirisTuru? KayitSekli { get; set; }

    /// <summary>Öğretim türü; gönderimde profilden kopyalanır.</summary>
    public OgretimTuru? OgretimTuru { get; set; }

    // ---- 2. adım: belgeler ----

    public ICollection<Belge> Belgeler { get; set; } = new List<Belge>();

    public ICollection<TranskriptDersi> TranskriptDersleri { get; set; } = new List<TranskriptDersi>();

    // ---- 3. adım: muafiyet talebi (Md. 10) ----

    public MuafiyetTalebiTuru? TalepTuru { get; set; }

    /// <summary>"Yalnızca seçtiğim dersler" seçildiyse diğer derslerden neden muafiyet istenmediği; bu durumda zorunludur.</summary>
    public string? TalepGerekcesi { get; set; }

    // ---- Komisyon değerlendirmesi (Md. 13–14; B6.4) ----

    /// <summary>
    /// Gönderimde o anki geçerli müfredat (Md. 27); sonra değişmez, müfredat değişikliği başvuruyu etkilemez. Taslakta ve
    /// geçerli müfredat yokken gönderilmiş eski başvurularda boştur; boşsa komisyon işlemi yapılamaz.
    /// </summary>
    public int? MufredatId { get; set; }

    public Mufredat? Mufredat { get; set; }

    public ICollection<Eslestirme> Eslestirmeler { get; set; } = new List<Eslestirme>();

    /// <summary>Başvuru düzeyinde komisyon notu; karara yazdırılır (Md. 14).</summary>
    public string? KomisyonNotu { get; set; }

    // "Kararı tamamla" anında saklanan sonuç (B6 kararı 10). Hepsi birlikte dolu ya da boştur; karar yeniden açılınca
    // boşaltılır. MuafiyetSiniri boşsa öğrenci affı istisnası uygulanmıştır.

    public decimal? MuafAkts { get; set; }

    public byte? IntibakSinifi { get; set; }

    /// <summary>Muaf AKTS 120'yi aştığı için sınıfı komisyon belirledi.</summary>
    public bool? SinifElleGirildi { get; set; }

    public byte? IntibakYariyili { get; set; }

    public decimal? MuafiyetSiniri { get; set; }

    public DateTime? KararTamamlanmaZamani { get; set; }

    public string? KararTamamlayanKullaniciId { get; set; }

    /// <summary>Karar tamamlandığı andaki komisyon imza bilgileri. Eski kararlarda boştur.</summary>
    public string? KararImzalari { get; set; }

    /// <summary>
    /// Eşzamanlılık belirteci (SQL Server <c>rowversion</c>). Her komisyon işlemi başvuruyu da güncellediği için eski
    /// sürümle gelen işlem reddedilir; kilitleme yoktur (B6 kararı 22).
    /// </summary>
    public byte[] SurumDamgasi { get; set; } = null!;

    // ---- Zaman bilgileri (UTC) ----

    public DateTime OlusturulmaZamani { get; set; }

    public DateTime GuncellenmeZamani { get; set; }

    public DateTime? GonderilmeZamani { get; set; }

    bool IOgrenciKaydi.GonderildiMi => Durum != BasvuruDurumu.Taslak;
}

/// <summary>
/// Başvuru durumu (Yönerge Md. 12). Sayısal saklanır; değerler değiştirilmez. Taslak dışındaki durumlar iş akışını
/// gösterir; Fakülte Yönetim Kurulu kararı değildir.
/// </summary>
public enum BasvuruDurumu : byte
{
    Taslak = 1,
    Yeni = 2,
    Inceleniyor = 3,
    KararHazir = 4,
    UstYaziHazir = 5,
    DekanligaGonderildi = 6
}

/// <summary>Muafiyet talebinin kapsamı (Md. 10, 3. adım). Sayısal saklanır; değerler değiştirilmez.</summary>
public enum MuafiyetTalebiTuru : byte
{
    /// <summary>"Uygun olan tüm derslerden muaf olmak istiyorum."</summary>
    TumUygunDersler = 1,

    /// <summary>"Yalnızca seçtiğim derslerden muafiyet istiyorum." Dersler tek tek işaretlenir, gerekçe zorunludur.</summary>
    SecilenDersler = 2
}
