namespace Intibak.Web.Domain;

/// <summary>
/// Başvuruya yüklenen belge (Yönerge Md. 7–9). Dosyanın kendisi diskte, web kökü dışında rastgele bir adla tutulur
/// (<see cref="DepoAdi"/>); burada yalnızca bilgileri vardır. Yüklenen belge değiştirilmez; personel orijinali görür.
/// </summary>
public class Belge : IOgrenciKaydi
{
    public int Id { get; set; }

    public int BasvuruId { get; set; }

    public MuafiyetBasvurusu Basvuru { get; set; } = null!;

    public BelgeTuru Tur { get; set; }

    /// <summary>Öğrencinin yüklediği dosyanın adı; yalnızca gösterim içindir, diskteki adla ilgisi yoktur.</summary>
    public required string OrijinalAd { get; set; }

    /// <summary>Diskteki dosya adı (rastgele, tahmin edilemez). Kullanıcıya gösterilmez.</summary>
    public required string DepoAdi { get; set; }

    public long Boyut { get; set; }

    /// <summary>Dosya içeriğinin SHA-256 özeti (64 onaltılık karakter); dosyanın değişmediğini doğrulamak için.</summary>
    public required string Sha256 { get; set; }

    public DateTime YuklenmeZamani { get; set; }

    /// <summary>Belge kontrolünün sonucu (Md. 8).</summary>
    public BelgeKontrolDurumu KontrolDurumu { get; set; } = BelgeKontrolDurumu.KontrolEdilmedi;

    /// <summary>Kontrolün açıklaması (ör. "e-Devlet barkodlu transkript, ad ve numara eşleşiyor").</summary>
    public string? KontrolNotu { get; set; }

    /// <summary>Belgenin sahibi, bağlı olduğu başvurunun öğrencisidir; yetki denetimi için başvuruyla birlikte yüklenmelidir.</summary>
    string IOgrenciKaydi.OgrenciKullaniciId => Basvuru.OgrenciKullaniciId;

    bool IOgrenciKaydi.GonderildiMi => Basvuru.Durum != BasvuruDurumu.Taslak;
}

/// <summary>Belge türü (Md. 9). Sayısal saklanır; değerler değiştirilmez.</summary>
public enum BelgeTuru : byte
{
    Transkript = 1,
    DersIcerigi = 2,

    /// <summary>Yabancı dilde alınmış dersler için kurum veya noter onaylı Türkçe içerik (Md. 6/4).</summary>
    OnayliTurkceIcerik = 3,

    /// <summary>Öğrenci adına personelin kaydettiği başvurunun dilekçesi (Md. 9).</summary>
    Dilekce = 4,
}

public enum BelgeKontrolDurumu : byte
{
    /// <summary>Otomatik kontrol yapılmadı (yapay zekâ kapalı); komisyon elle inceler (kullanıcı kararı, 29.10.2026).</summary>
    KontrolEdilmedi = 1,
    Gecti = 2,
    Gecmedi = 3,
    ElleDogrulandi = 4,
}
