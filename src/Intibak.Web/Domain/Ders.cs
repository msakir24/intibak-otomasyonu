namespace Intibak.Web.Domain;

/// <summary>
/// Müfredattaki bir ders (Yönerge Md. 27). Seçmeli dersler de kendi kredi ve AKTS değerleriyle burada tutulur;
/// hangi havuzda oldukları <see cref="HavuzDersi"/> üzerinden bağlanır.
/// </summary>
public class Ders
{
    public int Id { get; set; }

    public int MufredatId { get; set; }

    public Mufredat Mufredat { get; set; } = null!;

    /// <summary>Ders kodu; metin olarak tutulur (baştaki sıfırlar kaybolmasın). Müfredat içinde benzersizdir.</summary>
    public required string Kod { get; set; }

    public required string Ad { get; set; }

    /// <summary>
    /// Dersin yarıyılı. Yalnızca seçmeli derslerde boş olabilir; seçmelinin hangi yarıyılda alınacağı
    /// havuzun seçim kuralından gelir.
    /// </summary>
    public byte? Yariyil { get; set; }

    /// <summary>Yerel kredi; ondalıklı olabilir (ör. 3,5). Negatif olamaz.</summary>
    public decimal Kredi { get; set; }

    /// <summary>AKTS; negatif olamaz.</summary>
    public decimal Akts { get; set; }

    public int OgretimDiliId { get; set; }

    public OgretimDili OgretimDili { get; set; } = null!;

    public DersTuru Tur { get; set; }

    /// <summary>Haftalık teorik ders saati (resmî müfredat PDF'i); bilinmiyorsa boş.</summary>
    public byte? TeorikSaat { get; set; }

    /// <summary>Haftalık uygulama/laboratuvar saati (resmî müfredat PDF'i); bilinmiyorsa boş.</summary>
    public byte? UygulamaSaat { get; set; }

    /// <summary>Ders içeriği (düz metin); içerik karşılaştırmasında kullanılır (Yönerge Md. 13, 27).</summary>
    public string? Icerik { get; set; }

    /// <summary>
    /// İçeriğin durumu. Kaynakta içerik yoksa bu açıkça "yok" olarak işaretlenir; içerik uydurulmaz. Yalnızca "mevcut" ve
    /// "eksik" durumunda <see cref="Icerik"/> doludur.
    /// </summary>
    public IcerikDurumu IcerikDurumu { get; set; } = IcerikDurumu.Alinmadi;

    /// <summary>İçeriğin alındığı yer (ör. dersin Bologna sayfası). İçerik doluysa zorunludur.</summary>
    public string? IcerikKaynagi { get; set; }

    /// <summary>
    /// İçerik kaynağının adı (ör. "Selçuk Üniversitesi Bologna Bilgi Paketi"); <see cref="IcerikKaynagi"/> o kaynaktaki
    /// adrestir. Kaynak adresi doluysa ad da doludur.
    /// </summary>
    public string? IcerikKaynakAdi { get; set; }

    /// <summary>İçeriğin kaynaktan alındığı an (UTC). Kaynak kontrol edildiyse (mevcut, eksik, yok) doludur.</summary>
    public DateTime? IcerikAlinmaZamani { get; set; }

    /// <summary>Bu dersin bilgileri için kaynaklar arasında bulunan farklar.</summary>
    public ICollection<DersKaynakFarki> KaynakFarklari { get; set; } = new List<DersKaynakFarki>();

    /// <summary>Yarıyıl içindeki sıra (intibak tablosu düzeni).</summary>
    public int? Sira { get; set; }

    /// <summary>Dersin bulunduğu seçmeli havuzlar (çoktan çoğa bağlantı satırları).</summary>
    public ICollection<HavuzDersi> HavuzDersleri { get; set; } = new List<HavuzDersi>();

    /// <summary>Yıllara göre yaz okulunda açılma kayıtları; o yıl için kayıt yoksa "Belirtilmedi".</summary>
    public ICollection<DersYazOkuluDurumu> YazOkuluDurumlari { get; set; } = new List<DersYazOkuluDurumu>();
}
