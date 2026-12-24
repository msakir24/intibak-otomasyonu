using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Web.Services;

/// <summary>
/// Müfredat verisinin deterministik kuralları (B3 1. aşama). Aynı kurallar veritabanında CHECK kısıtı olarak da vardır
/// (Data/Configurations); burada, veritabanına gitmeden anlaşılır hata vermek ve test edebilmek için bulunur.
/// </summary>
public static class MufredatKurallari
{
    /// <summary>Lisans programı sekiz yarıyıldır (Bilgisayar Mühendisliği müfredatı, Senato 24.07.2026, 2026-37).</summary>
    public const byte EnAzYariyil = 1;
    public const byte EnFazlaYariyil = 8;

    public const int IcerikKaynagiEnUzun = 500;
    public const int IcerikKaynakAdiEnUzun = 200;
    public const int FarkKaynakEnUzun = 200;
    public const int FarkDegerEnUzun = 400;
    public const int FarkAciklamaEnUzun = 1000;

    public static bool YariyilGecerliMi(int yariyil) => yariyil is >= EnAzYariyil and <= EnFazlaYariyil;

    /// <summary>
    /// İçerik alanlarının birbiriyle tutarlılığı. Tutarlıysa null, değilse nedeni döner.
    /// <list type="bullet">
    /// <item>Alınmadı: içerik, kaynak ve alınma zamanı boş.</item>
    /// <item>Mevcut / Eksik: içerik dolu; kaynak ve alınma zamanı dolu (içeriğin nereden geldiği korunur).</item>
    /// <item>Yok: içerik boş (uydurulmaz); kaynak ve alınma zamanı dolu (nereye bakıldığı korunur).</item>
    /// </list>
    /// </summary>
    public static string? IcerikTutarsizligi(IcerikDurumu durum, string? icerik, string? kaynak, DateTime? alinmaZamani)
    {
        var icerikVar = !string.IsNullOrWhiteSpace(icerik);
        var kaynakVar = !string.IsNullOrWhiteSpace(kaynak);
        var zamanVar = alinmaZamani is not null;

        return durum switch
        {
            IcerikDurumu.Alinmadi when icerikVar || kaynakVar || zamanVar =>
                "İçerik alınmadıysa içerik, kaynak ve alınma zamanı boş olmalıdır.",
            IcerikDurumu.Mevcut or IcerikDurumu.Eksik when !icerikVar =>
                "İçerik mevcut veya eksik olarak işaretlendiyse içerik metni boş olamaz.",
            IcerikDurumu.Yok when icerikVar =>
                "İçerik yok olarak işaretlendiyse içerik metni boş olmalıdır.",
            IcerikDurumu.Mevcut or IcerikDurumu.Eksik or IcerikDurumu.Yok when !kaynakVar || !zamanVar =>
                "Kontrol edilen içeriğin kaynağı ve alınma zamanı belirtilmelidir.",
            _ when !Enum.IsDefined(durum) => "Geçersiz içerik durumu.",
            _ => null,
        };
    }

    /// <summary>
    /// Kaynak farkı yalnızca değerler gerçekten farklıysa kaydedilir. Karşılaştırma veritabanındaki CHECK kısıtıyla aynıdır
    /// (Turkish_CI_AS): kırpılmış, Türkçe kurallarla büyük/küçük harfe duyarsız. Yalnızca harf büyüklüğü farkı fark değildir.
    /// </summary>
    public static string? KaynakFarkiHatasi(string esasDeger, string karsiDeger) =>
        TurkceKarsilastirma.AdEsit(esasDeger, karsiDeger)
            ? "Esas ve karşı kaynaktaki değerler aynı; fark kaydı gerekmez."
            : null;
}
