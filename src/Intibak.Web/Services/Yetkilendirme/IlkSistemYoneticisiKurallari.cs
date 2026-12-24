using Intibak.Web.Domain;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>
/// "İlk sistem yöneticisi" komutunun deterministik kuralları; veritabanına bağlı değildir. Komut yalnızca sistemde hiç
/// sistem yöneticisi yokken çalışır ve yalnızca <see cref="Roller.SistemYoneticisi"/> rolünü verir. Bu yoldan ikinci bir
/// yönetici üretilemez; yönetim ekranı ve <c>personel-hesap</c> komutu da bu rolü atayamaz.
/// </summary>
public static class IlkSistemYoneticisiKurallari
{
    /// <summary>Komutun verebildiği tek rol.</summary>
    public const string VerilenRol = Roller.SistemYoneticisi;

    /// <summary>Denetim kaydının ayrıntısına yazılan, hesabın bu komutla açıldığını gösteren etiket (parola içermez).</summary>
    public const string Kaynak = "ilk-sistem-yoneticisi";

    public static string YoneticiVarIletisi { get; } =
        "Sistemde zaten bir sistem yöneticisi hesabı var; bu komut yalnızca hiç sistem yöneticisi yokken çalışır. " +
        "Bu yoldan ikinci bir yönetici oluşturulamaz.";

    /// <summary>Hesap adı ve ad soyad kuralları (personel hesaplarıyla aynı sınırlar); rol sorulmaz, sabittir.</summary>
    public static IReadOnlyList<string> GirdiHatalari(string? kullaniciAdi, string? adSoyad)
    {
        var hatalar = new List<string>();
        if (string.IsNullOrWhiteSpace(kullaniciAdi))
        {
            hatalar.Add("Kullanıcı numarası boş olamaz.");
        }
        else if (kullaniciAdi.Any(char.IsWhiteSpace) || kullaniciAdi.Length > PersonelHesapKurallari.KullaniciAdiEnUzun)
        {
            hatalar.Add($"Kullanıcı numarası boşluk içeremez ve en fazla {PersonelHesapKurallari.KullaniciAdiEnUzun} karakter olabilir.");
        }

        if (string.IsNullOrWhiteSpace(adSoyad))
        {
            hatalar.Add("Ad soyad boş olamaz.");
        }
        else if (adSoyad.Trim().Length > PersonelHesapKurallari.AdSoyadEnUzun)
        {
            hatalar.Add($"Ad soyad en fazla {PersonelHesapKurallari.AdSoyadEnUzun} karakter olabilir.");
        }
        return hatalar;
    }

    /// <summary>
    /// Parola kuralı: Identity ile aynı (<see cref="PersonelHesapKurallari.ParolaHatasi"/>) ve web formundaki üst sınır.
    /// İleti parolayı içermez; son sözü yine Identity söyler.
    /// </summary>
    public static string? ParolaHatasi(string? parola)
    {
        if (string.IsNullOrEmpty(parola)) return "Parola boş olamaz.";
        if (parola.Length > PersonelHesapKurallari.ParolaEnUzun)
        {
            return $"Parola en fazla {PersonelHesapKurallari.ParolaEnUzun} karakter olabilir.";
        }
        return PersonelHesapKurallari.ParolaHatasi(parola);
    }
}
