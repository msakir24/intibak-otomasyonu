using System.ComponentModel.DataAnnotations;

namespace Intibak.Web.ViewModels;

public class GirisViewModel
{
    [Display(Name = "Öğrenci / Personel Numarası")]
    [Required(ErrorMessage = "Öğrenci veya personel numaranızı girin.")]
    [RegularExpression(@"^\d{5,12}$", ErrorMessage = "Numara yalnızca rakamlardan oluşmalıdır.")]
    public string KullaniciNo { get; set; } = string.Empty;

    [Display(Name = "Şifre")]
    // Üst sınır: çok uzun girdiyle anonim giriş ucunda pahalı parola işleme (Unicode normalizasyonu, özetleme) tetiklenmesin.
    // Kayıt ve şifre yenilemedeki 128 sınırıyla aynı.
    [Required(ErrorMessage = "Şifrenizi girin.")]
    [StringLength(128, ErrorMessage = "Şifre en fazla 128 karakter olabilir.")]
    [DataType(DataType.Password)]
    public string Sifre { get; set; } = string.Empty;
}
