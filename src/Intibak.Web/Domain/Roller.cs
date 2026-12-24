namespace Intibak.Web.Domain;

/// <summary>
/// Kullanıcı rolleri (Yönerge Md. 4). Adlar veritabanındaki rol adlarıdır; değiştirilirse migration gerekir.
/// </summary>
public static class Roller
{
    /// <summary>Yalnızca kendi başvurularını ve belgelerini görür ve yönetir.</summary>
    public const string Ogrenci = "Ogrenci";

    /// <summary>Dönemdeki başvuruları görür, eşleştirir, karar girer.</summary>
    public const string KomisyonUyesi = "KomisyonUyesi";

    /// <summary>Komisyon üyesinin yetkilerine ek olarak kural ayarlarını değiştirir.</summary>
    public const string KomisyonBaskani = "KomisyonBaskani";

    /// <summary>Başvuruları görüntüler; müfredatı ve ayarları düzenler.</summary>
    public const string BolumBaskani = "BolumBaskani";

    /// <summary>Kullanıcı hesapları ve teknik ayarlar. Başvuru içeriğine erişimi yoktur.</summary>
    public const string SistemYoneticisi = "SistemYoneticisi";

    public static IReadOnlyList<string> Tumu { get; } = [Ogrenci, KomisyonUyesi, KomisyonBaskani, BolumBaskani, SistemYoneticisi];
}
