using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Intibak.Web.ViewModels;

public sealed class OgrenciKayitEpostaModeli
{
    [Display(Name = "Kurumsal öğrenci e-postası")]
    [Required(ErrorMessage = "Kurumsal öğrenci e-postanızı girin.")]
    [StringLength(254)]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    public string Eposta { get; set; } = "";

    [BindNever]
    public bool Kullanilabilir { get; set; }
}

public sealed class OgrenciKayitParolaModeli
{
    public string Kod { get; set; } = "";

    [Display(Name = "Yeni şifre")]
    [Required]
    [StringLength(128, MinimumLength = 10)]
    [DataType(DataType.Password)]
    public string Sifre { get; set; } = "";

    [Display(Name = "Yeni şifre (tekrar)")]
    [Required]
    [Compare(nameof(Sifre))]
    [DataType(DataType.Password)]
    public string SifreTekrari { get; set; } = "";
}

public sealed record OgrenciKayitDurumModeli(string Baslik, string Aciklama, bool YenidenIste = false);
