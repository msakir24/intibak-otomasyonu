namespace Intibak.Web.Services.YapayZeka;

/// <summary>
/// Metni, anlam benzerliği için uzunluğu 1 olan bir vektöre çevirir (AŞ9). Model kurum içinde çalışır; metin dışarı
/// gönderilmez, günlüğe yazılmaz. Testlerde sahte bir sürümle değiştirilir.
/// </summary>
public interface IMetinGomucu
{
    /// <summary>Model yapılandırılmamış, yüklenemiyor veya metni işleyemiyorsa <c>null</c>; çağıran akış bozulmaz.</summary>
    float[]? Gom(string metin);

    /// <summary>Bölüm derslerinin gömmelerinin saklanacağı dosya; <c>null</c> ise yalnızca bellekte tutulur.</summary>
    string? OnbellekDosyasi => null;
}
