namespace Intibak.Web.Domain;

/// <summary>
/// Yaz okulu başvurusunun belgesi: transkript (zorunlu, Md. 9) veya isteğe bağlı ders içeriği. Muafiyet belgelerinden
/// (<see cref="Belge"/>) ayrı tablodadır; dosya deposu ve doğrulama kuralları ortaktır.
/// </summary>
public class YazOkuluBelgesi : IOgrenciKaydi
{
    public int Id { get; set; }

    public int BasvuruId { get; set; }

    public YazOkuluBasvurusu Basvuru { get; set; } = null!;

    /// <summary>Yalnızca <see cref="BelgeTuru.Transkript"/> veya <see cref="BelgeTuru.DersIcerigi"/>.</summary>
    public BelgeTuru Tur { get; set; }

    public required string OrijinalAd { get; set; }

    /// <summary>Diskteki dosya adı (rastgele). Kullanıcıya gösterilmez.</summary>
    public required string DepoAdi { get; set; }

    public long Boyut { get; set; }

    public required string Sha256 { get; set; }

    public DateTime YuklenmeZamani { get; set; }

    public BelgeKontrolDurumu KontrolDurumu { get; set; } = BelgeKontrolDurumu.KontrolEdilmedi;

    public string? KontrolNotu { get; set; }

    string IOgrenciKaydi.OgrenciKullaniciId => Basvuru.OgrenciKullaniciId;

    bool IOgrenciKaydi.GonderildiMi => Basvuru.Durum != YazOkuluBasvuruDurumu.Taslak;
}
