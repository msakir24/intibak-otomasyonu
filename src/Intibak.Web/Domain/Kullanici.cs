using Microsoft.AspNetCore.Identity;

namespace Intibak.Web.Domain;

/// <summary>
/// Sisteme giriş yapan kişi (öğrenci veya personel). Kullanıcı adı öğrenci numarası ya da personel numarasıdır.
/// Parola Identity'nin parola özeti (hash) olarak saklanır; düz metin parola tutulmaz. T.C. kimlik no saklanmaz.
/// Hangi işlemleri yapabileceği rollerden gelir (<see cref="Roller"/>).
/// </summary>
public class Kullanici : IdentityUser
{
    public required string AdSoyad { get; set; }
}
