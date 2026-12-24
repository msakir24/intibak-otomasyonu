using System.Globalization;
using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;

namespace Intibak.Web.ViewModels;

/// <summary>
/// Yeni personel hesabı formu (sistem yöneticisi ekranı). Parola alanları hiçbir zaman sayfaya geri yazılmaz; hata
/// durumunda form yeniden çizilirken <see cref="ParolayiTemizle"/> çağrılır.
/// </summary>
public sealed class YeniPersonelHesabiFormu
{
    public string? KullaniciAdi { get; set; }
    public string? AdSoyad { get; set; }
    public string? Rol { get; set; }
    public string? Parola { get; set; }
    public string? ParolaTekrar { get; set; }

    public void ParolayiTemizle()
    {
        Parola = null;
        ParolaTekrar = null;
    }

    /// <summary>Forma uyan hata iletileri; Identity'nin parola kuralları hesap oluşturulurken ayrıca uygulanır.</summary>
    public IReadOnlyList<string> Hatalar()
    {
        var hatalar = new List<string>(PersonelHesapKurallari.EklemeHatalari(KullaniciAdi, AdSoyad, Rol));
        if (string.IsNullOrEmpty(Parola))
        {
            hatalar.Add("Parola boş olamaz.");
        }
        else if (Parola.Length > PersonelHesapKurallari.ParolaEnUzun)
        {
            hatalar.Add($"Parola en fazla {PersonelHesapKurallari.ParolaEnUzun} karakter olabilir.");
        }
        else if (!string.Equals(Parola, ParolaTekrar, StringComparison.Ordinal))
        {
            hatalar.Add("Parolalar birbirinden farklı.");
        }
        else if (PersonelHesapKurallari.ParolaHatasi(Parola) is { } parolaHatasi)
        {
            hatalar.Add(parolaHatasi);
        }
        return hatalar;
    }
}

/// <summary>Bir personelin rolünü değiştirme isteği (kullanıcı adı ve yeni rol; yetki ve kurallar sunucuda denetlenir).</summary>
public sealed class RolDegistirFormu
{
    public string? KullaniciAdi { get; set; }
    public string? Rol { get; set; }
}

public sealed record RolSecenegi(string Deger, string Ad);

/// <summary>Bir personel hesabını kapatma veya açma isteği (yalnızca kullanıcı adı; yetki ve kurallar sunucuda denetlenir).</summary>
public sealed class HesapDurumuFormu
{
    public string? KullaniciAdi { get; set; }
}

public sealed record PersonelHesapSatirModeli(string KullaniciAdi, string AdSoyad, string RolAdi, string? GecerliRol,
    bool RoluDegistirilebilir, bool Kendisi, bool Kilitli, string DurumAdi, bool Kapali = false)
{
    /// <summary>Kapatma/açma düğmesi: rol değiştirmeyle aynı koşul (yalnızca personel hesabı, yöneticinin kendi hesabı değil).</summary>
    public bool DurumuDegistirilebilir => RoluDegistirilebilir;
}

public sealed record PersonelHesapEkraniModeli(IReadOnlyList<PersonelHesapSatirModeli> Satirlar,
    IReadOnlyList<RolSecenegi> Roller, YeniPersonelHesabiFormu Form)
{
    public static IReadOnlyList<RolSecenegi> RolSecenekleri { get; } =
        PersonelHesapKurallari.AtanabilirRoller.Select(r => new RolSecenegi(r, PersonelOturumu.RolAdi(r))).ToList();

    public static PersonelHesapEkraniModeli Olustur(IReadOnlyList<PersonelHesapSatiri> hesaplar, string? oturumKullaniciId,
        YeniPersonelHesabiFormu form) => new(hesaplar.Select(h => Satir(h, oturumKullaniciId)).ToList(), RolSecenekleri, form);

    private static PersonelHesapSatirModeli Satir(PersonelHesapSatiri h, string? oturumKullaniciId) => new(
        h.KullaniciAdi,
        h.AdSoyad,
        string.Join(", ", h.Roller.Select(PersonelOturumu.RolAdi)),
        h.RoluDegistirilebilir ? h.Roller[0] : null,
        h.RoluDegistirilebilir && h.Id != oturumKullaniciId,
        h.Id == oturumKullaniciId,
        h.Kilitli,
        DurumAdi(h),
        h.Kapali);

    // "Kapalı": yönetici kapatması (süresiz); "Kilitli (tarih)": art arda hatalı girişten gelen geçici kilit.
    private static string DurumAdi(PersonelHesapSatiri h)
    {
        if (!h.Kilitli || h.KilitBitisi is not { } bitis) return "Etkin";
        if (h.Kapali) return "Kapalı";
        return $"Kilitli ({TurkiyeZamani.Yerel(bitis.UtcDateTime).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)} tarihine kadar)";
    }
}
