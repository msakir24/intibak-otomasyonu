using System.ComponentModel.DataAnnotations;
using Intibak.Web.Domain;
using Intibak.Web.Services;

namespace Intibak.Web.ViewModels;

public record BasvuruSatiriViewModel(
    int Id,
    string BasvuruNo,
    string Durum,
    bool Taslak,
    string? Donem,
    DateTime OlusturulmaZamani,
    DateTime GuncellenmeZamani);

public class BasvurularimViewModel
{
    /// <summary>Öğrencinin muafiyet başvurusu; eğitim süresince en fazla bir tane olur (Md. 10).</summary>
    public BasvuruSatiriViewModel? Muafiyet { get; init; }
}

public class YeniBasvuruViewModel
{
    public required bool ProfilDolu { get; init; }
}

/// <summary>1. adım: kayıt bilgileri (Md. 10). Kayıt şekli ve öğretim türü profilden gelir, formda yoktur.</summary>
public class KayitBilgileriFormu
{
    [Display(Name = "Geldiğiniz üniversite")]
    [Required(ErrorMessage = "Geldiğiniz üniversiteyi girin.")]
    [StringLength(BasvuruKurallari.UniversiteEnUzun, ErrorMessage = "En fazla {1} karakter olabilir.")]
    public string? GeldigiUniversite { get; set; }

    [Display(Name = "Fakülte / program")]
    [Required(ErrorMessage = "Geldiğiniz fakülteyi ve programı girin.")]
    [StringLength(BasvuruKurallari.FakulteProgramEnUzun, ErrorMessage = "En fazla {1} karakter olabilir.")]
    public string? GeldigiFakulteProgram { get; set; }
}

public enum BasvuruAdimDurumu
{
    Tamamlandi,
    Simdiki,
    Baslanmadi,

    /// <summary>Adım henüz yapılmadı (geliştirme aşaması); öğrenci bu adıma geçemez.</summary>
    Hazirlaniyor
}

/// <summary>Başvuru adımı. <paramref name="Eylem"/> doluysa adım bağlantıdır (öğrenci o adıma geçebilir).</summary>
public record BasvuruAdimi(int No, string Baslik, BasvuruAdimDurumu Durum, string? Eylem);

/// <summary>Taslak sayfalarının yan bölümü: adımlar ve başvuru bilgileri.</summary>
public record BasvuruYanModeli(
    int Id,
    string BasvuruNo,
    DateTime OlusturulmaZamani,
    DateTime GuncellenmeZamani,
    IReadOnlyList<BasvuruAdimi> Adimlar,
    int AcikAdim);

public class BasvuruDuzenleViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public required string KayitSekli { get; init; }
    public required string OgretimTuru { get; init; }
    public required KayitBilgileriFormu Form { get; init; }
}

public record BelgeSatiri(int Id, string Tur, string Ad, long Boyut, DateTime YuklenmeZamani, string Kontrol, bool KontrolEdildi);

public class BelgelerViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public required IReadOnlyList<BelgeSatiri> Belgeler { get; init; }
    public required bool YeniBelgeEklenebilir { get; init; }
    public required IReadOnlyList<DersSatiri> Dersler { get; init; }
    public required bool YeniDersEklenebilir { get; init; }

    /// <summary>Ders formundaki içerik belgesi seçenekleri (ders içeriği ve onaylı Türkçe içerik belgeleri).</summary>
    public required IReadOnlyList<(int Id, string Ad)> IcerikBelgeleri { get; init; }

    public required DersFormu DersFormu { get; init; }

    /// <summary>Transkript PDF'inden okunan, henüz girilmemiş satırlar. Öneridir; kayıt öğrencinin onayıyla oluşur.</summary>
    public IReadOnlyList<Intibak.Web.Services.Belgeler.TranskriptSatiri> Oneriler { get; init; } = [];
}

public record DersSatiri(int Id, string Kod, string Ad, string Kredi, string? Akts, string HarfNotu, bool Basarisiz,
    bool YabanciDil, string? IcerikBelgesi, string? HaftalikSaat);

/// <summary>Transkript dersi formu (Md. 7). Kredi ve AKTS metin olarak alınır; virgül ve nokta ayraç kabul edilir.</summary>
public class DersFormu
{
    [Display(Name = "Ders kodu")]
    [Required(ErrorMessage = "Ders kodunu girin.")]
    [StringLength(DersKurallari.KodEnUzun, ErrorMessage = "En fazla {1} karakter olabilir.")]
    public string? Kod { get; set; }

    [Display(Name = "Ders adı")]
    [Required(ErrorMessage = "Ders adını girin.")]
    [StringLength(DersKurallari.AdEnUzun, ErrorMessage = "En fazla {1} karakter olabilir.")]
    public string? Ad { get; set; }

    [Display(Name = "Kredi")]
    [Required(ErrorMessage = "Krediyi girin.")]
    public string? Kredi { get; set; }

    [Display(Name = "AKTS")]
    public string? Akts { get; set; }

    /// <summary>Haftalık ders saati (R8); transkriptte AKTS yazmıyorsa zorunludur. Metin olarak alınır, sunucuda ayrıştırılır.</summary>
    [Display(Name = "Haftalık saat")]
    public string? HaftalikSaat { get; set; }

    [Display(Name = "Harf notu")]
    [Required(ErrorMessage = "Harf notunu seçin.")]
    public HarfNotu? HarfNotu { get; set; }

    [Display(Name = "Yabancı dilde alındı")]
    public bool YabanciDil { get; set; }

    [Display(Name = "İçeriğin bulunduğu belge")]
    public int? IcerikBelgeId { get; set; }
}

public class DersDuzenleViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public required int DersId { get; init; }
    public required IReadOnlyList<(int Id, string Ad)> IcerikBelgeleri { get; init; }
    public required DersFormu Form { get; init; }
}

public record TalepDersi(int Id, string Kod, string Ad, string HarfNotu, bool Basarisiz, bool Secili);

public class TalepViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public required IReadOnlyList<TalepDersi> Dersler { get; init; }
    public MuafiyetTalebiTuru? TalepTuru { get; init; }
    public string? Gerekce { get; init; }
}

public class GonderViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public required string GeldigiUniversite { get; init; }
    public required string GeldigiFakulteProgram { get; init; }
    public required string KayitSekli { get; init; }
    public required string OgretimTuru { get; init; }
    public required string Talep { get; init; }
    public string? Gerekce { get; init; }
    public required IReadOnlyList<string> TalepEdilenDersler { get; init; }
    public required IReadOnlyList<string> Belgeler { get; init; }
    public required string Donem { get; init; }

    /// <summary>Boşsa başvuru gönderilebilir.</summary>
    public required IReadOnlyList<string> Eksikler { get; init; }
}
