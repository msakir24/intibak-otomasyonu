using Intibak.Web.Domain;
using Microsoft.AspNetCore.Authorization;

namespace Intibak.Web.Services.Yetkilendirme;

/// <summary>
/// Rol tabanlı yetki politikaları. Controller'lar rol adı yerine politika adı kullanır; böylece "kim ne yapabilir"
/// tek yerde tanımlanır. Belirli bir kayda (ör. başvuru) erişim ayrıca <see cref="KayitYetkiIsleyicisi"/> ile denetlenir.
/// </summary>
public static class Politikalar
{
    public const string Ogrenci = nameof(Ogrenci);

    /// <summary>Bölüm paneline giriş: komisyon üyesi, komisyon başkanı ve bölüm başkanı. Bölüm alanındaki her controller bunu ister.</summary>
    public const string BolumPaneli = nameof(BolumPaneli);

    /// <summary>Gönderilmiş başvuruları görüntüleme (salt okunur): komisyon üyesi, komisyon başkanı ve bölüm başkanı.</summary>
    public const string BasvuruGoruntuleme = nameof(BasvuruGoruntuleme);

    /// <summary>Başvuruları değerlendirme (eşleştirme, karar girme): komisyon üyesi ve başkanı. Bölüm başkanı değerlendiremez.</summary>
    public const string Komisyon = nameof(Komisyon);

    /// <summary>Kural ayarlarını değiştirme: yalnızca komisyon başkanı.</summary>
    public const string KuralAyarlari = nameof(KuralAyarlari);

    /// <summary>Komisyon imzalarını ve üst yazı şablonunu düzenleme.</summary>
    public const string BelgeAyarlari = nameof(BelgeAyarlari);

    /// <summary>Müfredatı düzenleme: bölüm başkanı.</summary>
    public const string MufredatYonetimi = nameof(MufredatYonetimi);

    /// <summary>Kullanıcı hesapları ve teknik ayarlar: sistem yöneticisi.</summary>
    public const string SistemYonetimi = nameof(SistemYonetimi);

    /// <summary>Kendi hesabıyla ilgili personel sayfaları (parola değiştirme): bütün personel rolleri.</summary>
    public const string PersonelHesabi = nameof(PersonelHesabi);

    /// <summary>
    /// Politikaları ekler. Varsayılan (fallback) politika oturum açmış kullanıcı ister: [AllowAnonymous] olmayan her
    /// uç nokta, üzerinde öznitelik unutulsa bile korunur.
    /// </summary>
    public static AuthorizationBuilder PolitikalariEkle(this AuthorizationBuilder builder) => builder
        .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
        .AddPolicy(Ogrenci, p => p.RequireRole(Roller.Ogrenci))
        .AddPolicy(BolumPaneli, p => p.RequireRole(Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani))
        .AddPolicy(BasvuruGoruntuleme, p => p.RequireRole(Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani))
        .AddPolicy(Komisyon, p => p.RequireRole(Roller.KomisyonUyesi, Roller.KomisyonBaskani))
        .AddPolicy(KuralAyarlari, p => p.RequireRole(Roller.KomisyonBaskani))
        .AddPolicy(BelgeAyarlari, p => p.RequireRole(Roller.KomisyonBaskani, Roller.BolumBaskani))
        .AddPolicy(MufredatYonetimi, p => p.RequireRole(Roller.BolumBaskani))
        .AddPolicy(SistemYonetimi, p => p.RequireRole(Roller.SistemYoneticisi))
        .AddPolicy(PersonelHesabi, p => p.RequireRole(
            Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani, Roller.SistemYoneticisi));
}
