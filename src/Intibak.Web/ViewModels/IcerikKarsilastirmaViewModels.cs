using Intibak.Web.Services.YapayZeka;

namespace Intibak.Web.ViewModels;

/// <summary>"İçerik karşılaştırma" sayfası (AŞ9.2). Hiçbir alanı saklanmaz.</summary>
public sealed record IcerikKarsilastirmaModeli
{
    public required int BasvuruId { get; init; }

    public required string BasvuruNo { get; init; }

    public required string AdSoyad { get; init; }

    /// <summary>Başvuruya müfredat bağlanmamışsa boş.</summary>
    public string? MufredatAdi { get; init; }

    /// <summary>Müfredatın içeriği olan dersleri, koda göre.</summary>
    public required IReadOnlyList<KarsilastirmaDersi> Dersler { get; init; }

    /// <summary>Karşılaştırmayı yalnızca komisyon üyeleri yapar.</summary>
    public required bool KarsilastirmaYapabilir { get; init; }

    public string? Metin { get; init; }

    /// <summary>Kullanıcının seçtiği bölüm dersi; boşsa en yakın ders gösterilir.</summary>
    public int? SecilenDersId { get; init; }

    public string? Hata { get; init; }

    public IcerikKarsilastirmaSonucu? Sonuc { get; init; }
}
