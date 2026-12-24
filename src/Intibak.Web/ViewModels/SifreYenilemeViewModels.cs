using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Intibak.Web.ViewModels;

public sealed class SifreYenilemeIstekModeli
{
    [Display(Name = "Doğrulanmış e-posta adresi")]
    [Required(ErrorMessage = "E-posta adresinizi girin.")]
    [StringLength(254, ErrorMessage = "E-posta adresi en fazla 254 karakter olabilir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    public string Eposta { get; set; } = "";

    [BindNever]
    public bool Kullanilabilir { get; set; }
}

public sealed class SifreYenilemeFormModeli
{
    public string Id { get; set; } = "";
    public string Kod { get; set; } = "";

    [Display(Name = "Yeni şifre")]
    [Required]
    [StringLength(128, MinimumLength = 10)]
    [DataType(DataType.Password)]
    public string Sifre { get; set; } = "";

    [Display(Name = "Yeni şifre (tekrar)")]
    [Required]
    [StringLength(128, MinimumLength = 10)]
    [Compare(nameof(Sifre))]
    [DataType(DataType.Password)]
    public string SifreTekrari { get; set; } = "";
}

public sealed record SifreYenilemeDurumModeli(string Baslik, string Aciklama, bool YenidenIste = false);
