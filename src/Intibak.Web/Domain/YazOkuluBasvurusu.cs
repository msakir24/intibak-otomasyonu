namespace Intibak.Web.Domain;

/// <summary>
/// Yaz okulunda başka üniversiteden ders alma başvurusu (Yönerge Md. 17). Ders alınmadan önceki ön değerlendirmedir;
/// izin Bölüm Kurulu görüşü ve Fakülte Yönetim Kurulu kararıyla sistem dışında kesinleşir (Md. 21). Öğrenci her yaz
/// döneminde en fazla bir başvuru yapar (Karar Y-9, geçici). Ön kontrol sonuçları saklanmaz; buradaki ve kartlardaki
/// dondurulmuş değerlerden yeniden hesaplanır.
/// </summary>
public class YazOkuluBasvurusu : IOgrenciKaydi
{
    public int Id { get; set; }

    /// <summary>Y-YYYY-NNNNN; taslak açılırken verilir, sonra değişmez.</summary>
    public required string BasvuruNo { get; set; }

    public required string OgrenciKullaniciId { get; set; }

    public Kullanici Ogrenci { get; set; } = null!;

    public int YazOkuluDonemiId { get; set; }

    public YazOkuluDonemi Donem { get; set; } = null!;

    /// <summary>Taslak açıldığı andaki geçerli müfredat; sonraki müfredat değişikliği başvuruyu etkilemez (Md. 27).</summary>
    public int MufredatId { get; set; }

    public Mufredat Mufredat { get; set; } = null!;

    public YazOkuluBasvuruDurumu Durum { get; set; } = YazOkuluBasvuruDurumu.Taslak;

    // ---- 1. adım: profilden ve numaradan gelenler (öğrenci değiştiremez; gönderimde dondurulur) ----

    public GirisTuru? GirisTuru { get; set; }

    public OgretimTuru? OgretimTuru { get; set; }

    /// <summary>Öğrenci numarasının ilk iki hanesinden türetilen yerleşme yılı (Md. 17).</summary>
    public short? YerlestigiYil { get; set; }

    /// <summary>
    /// Profildeki giriş yılının kopyası. <see cref="YerlestigiYil"/>'dan farklıysa taban puan sonucu "esas bölümce
    /// doğrulanmalı" diye işaretlenir (Karar Y-1, geçici).
    /// </summary>
    public short? ProfilGirisYili { get; set; }

    /// <summary>Karşılaştırmanın yapılacağı sınav: DGS ile gelende DGS, diğerlerinde YKS (Karar K-01, Y-2).</summary>
    public OsymSinavi? PuanSinavi { get; set; }

    /// <summary>
    /// Öğrencinin programının yerleştiği yıldaki taban puanı. ÖSYM tablosundan gelir, öğrenci girmez; yılın tablosu
    /// yüklenmemişse boştur ve kontrol "kontrol edilemedi" olur.
    /// </summary>
    public decimal? KendiTabanPuani { get; set; }

    /// <summary>Puanın okunduğu tablo sürümü; tablo sonradan değiştirilse de kaynak izlenebilir.</summary>
    public int? KendiPuanTabloId { get; set; }

    /// <summary>Yalnızca ÖBİS'ten gelir (Karar K-03); kaynak yoksa boştur. Öğrenci girmez.</summary>
    public decimal? Gano { get; set; }

    public string? GanoKaynagi { get; set; }

    public DateTime? GanoCekilmeZamani { get; set; }

    // ---- 1. adım: öğrencinin beyanı ----

    public StajDurumu? StajDurumu { get; set; }

    public DateOnly? StajBaslangic { get; set; }

    public DateOnly? StajBitis { get; set; }

    /// <summary>"Bu derslerle mezun olacağım." Dönemlik sınırları 5/20/30 yapar; sistem doğrulamaz.</summary>
    public bool MezuniyetBeyani { get; set; }

    /// <summary>Önceki yıllarda başka üniversitelerden alınan yaz okulu derslerinin toplam kredisi (birikimli sınır).</summary>
    public decimal? OncekiYazOkuluKredi { get; set; }

    public decimal? OncekiYazOkuluAkts { get; set; }

    /// <summary>Aynı yaz Selçuk Üniversitesinde alınan derslerin kredisi; isteğe bağlı beyan (Karar Y-18, geçici).</summary>
    public decimal? SuYazOkuluKredi { get; set; }

    public decimal? SuYazOkuluAkts { get; set; }

    // ---- 2. adım ----

    public ICollection<YazOkuluDersKarti> Kartlar { get; set; } = new List<YazOkuluDersKarti>();

    public ICollection<YazOkuluBelgesi> Belgeler { get; set; } = new List<YazOkuluBelgesi>();

    // ---- Komisyon (Md. 19) ----

    /// <summary>Son işlemi yapan komisyon üyesi. Başvuru kilitlenmez (Md. 4).</summary>
    public string? SonIslemYapanKullaniciId { get; set; }

    public DateTime? GorusTamamlanmaZamani { get; set; }

    // ---- Sonuç e-postası (Md. 20) ----

    public DateTime? SonucEpostasiZamani { get; set; }

    /// <summary>Son gönderim denemesinin hatası (adres içermez); yeniden denemede kullanılır.</summary>
    public string? SonucEpostasiHatasi { get; set; }

    /// <summary>Eşzamanlılık belirteci (rowversion). Kart ve görüş işlemleri de başvuru satırını günceller.</summary>
    public byte[] SurumDamgasi { get; set; } = null!;

    // ---- Zaman bilgileri (UTC) ----

    public DateTime OlusturulmaZamani { get; set; }

    public DateTime GuncellenmeZamani { get; set; }

    public DateTime? GonderilmeZamani { get; set; }

    bool IOgrenciKaydi.GonderildiMi => Durum != YazOkuluBasvuruDurumu.Taslak;
}

/// <summary>Başvurunun durumu. Sayısal saklanır; değerler değiştirilmez. Sonuç yayını dönem düzeyindedir.</summary>
public enum YazOkuluBasvuruDurumu : byte
{
    Taslak = 1,
    Gonderildi = 2,

    /// <summary>Komisyon bütün kartlara görüş verdi. İzin değildir; ön değerlendirmenin tamamlandığını gösterir.</summary>
    GorusTamamlandi = 3,
}

/// <summary>
/// Staj durumu. Kurumun kullandığı değerler bilinmiyor; yalnızca çakışma kontrolü için gereken iki değer vardır
/// (Karar Y-10, geçici).
/// </summary>
public enum StajDurumu : byte
{
    Yok = 1,
    Var = 2,
}
