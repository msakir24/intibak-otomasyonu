using System.ComponentModel.DataAnnotations;
using Intibak.Web.Domain;

namespace Intibak.Web.ViewModels;

/// <summary>Öğrencinin doldurduğu alanlar. Kimlik bilgileri formdan alınmaz; oturumdaki kullanıcıdan okunur.</summary>
public class ProfilFormu
{
    [Display(Name = "Cep telefonu")]
    [Required(ErrorMessage = "Cep telefonunuzu girin.")]
    [StringLength(20, ErrorMessage = "Cep telefonu en fazla 20 karakter olabilir.")]
    public string? CepTelefonu { get; set; }

    [Display(Name = "Bölüme giriş türü")]
    [Required(ErrorMessage = "Giriş türünü seçin.")]
    public GirisTuru? GirisTuru { get; set; }

    [Display(Name = "Giriş yılı")]
    [Required(ErrorMessage = "Giriş yılını girin.")]
    public int? GirisYili { get; set; }

    [Display(Name = "Öğretim türü")]
    [Required(ErrorMessage = "Öğretim türünü seçin.")]
    public OgretimTuru? OgretimTuru { get; set; }
}

public class ProfilViewModel
{
    public required string OgrenciNo { get; init; }
    public required string AdSoyad { get; init; }
    public string? KurumsalEposta { get; init; }

    /// <summary>Profil daha önce kaydedilmiş mi; değilse başvurudan önce doldurulması gerekir.</summary>
    public required bool Dolduruldu { get; init; }

    /// <summary>Gönderilmiş başvuru varsa profil kilitlenir.</summary>
    public required bool Duzenlenebilir { get; init; }

    public DateTime? GuncellenmeZamani { get; init; }

    public required ProfilFormu Form { get; init; }
}
