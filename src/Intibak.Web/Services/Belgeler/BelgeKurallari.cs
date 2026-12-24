using System.Text;
using Intibak.Web.Domain;

namespace Intibak.Web.Services.Belgeler;

/// <summary>
/// Yüklenen dosyanın deterministik kuralları (kullanıcı kararı, 29.10.2026): yalnızca PDF, en fazla 10 MB. Tür uzantıya
/// değil içeriğe göre denetlenir: dosya "%PDF-" imzasıyla başlamalıdır. Veritabanına ve diske bağlı değildir.
/// </summary>
public static class BelgeKurallari
{
    public const long EnBuyukBoyut = 10L * 1024 * 1024;

    /// <summary>Yükleme isteğinin üst sınırı (bkz. BasvurularimController.BelgeYukle).</summary>
    public const long YuklemeIstegiSiniri = 2 * EnBuyukBoyut;

    /// <summary>Bir başvurudaki en fazla belge sayısı; disk kullanımını sınırlar.</summary>
    public const int EnFazlaBelgeSayisi = 30;

    public const int AdEnUzun = 255;

    /// <summary>İmzayı okumak için gereken bayt sayısı.</summary>
    public const int ImzaUzunlugu = 5;

    private static readonly byte[] PdfImzasi = "%PDF-"u8.ToArray();

    public static IReadOnlyList<(BelgeTuru Deger, string Ad)> Turler { get; } =
    [
        (BelgeTuru.Transkript, "Transkript"),
        (BelgeTuru.DersIcerigi, "Ders içerikleri"),
        (BelgeTuru.OnayliTurkceIcerik, "Onaylı Türkçe ders içeriği"),
        (BelgeTuru.Dilekce, "Dilekçe"),
    ];

    public static IReadOnlyList<(BelgeTuru Deger, string Ad)> OgrenciTurleri { get; } =
        Turler.Where(t => t.Deger != BelgeTuru.Dilekce).ToArray();

    public static string Ad(BelgeTuru tur) => Turler.First(t => t.Deger == tur).Ad;

    /// <summary>Uyarı notu varsa onu, yoksa durum adını gösterir.</summary>
    public static string KontrolMetni(BelgeKontrolDurumu durum, string? not) =>
        not?.StartsWith(MetinBelgeKontrolu.UyariOneki, StringComparison.Ordinal) == true ? not : KontrolAdi(durum);

    public static string KontrolAdi(BelgeKontrolDurumu durum) => durum switch
    {
        BelgeKontrolDurumu.Gecti => "Kontrolden geçti",
        BelgeKontrolDurumu.Gecmedi => "Kontrolden geçmedi",
        BelgeKontrolDurumu.ElleDogrulandi => "Komisyon elle doğruladı",
        _ => "Otomatik kontrol yapılmadı",
    };

    /// <summary>Dosya kabul edilmiyorsa kullanıcıya gösterilecek nedeni, kabul ediliyorsa null döner.</summary>
    public static string? DosyaHatasi(string? ad, long boyut, ReadOnlySpan<byte> bas)
    {
        if (boyut <= 0) return "Dosya boş.";
        if (boyut > EnBuyukBoyut) return "Dosya en fazla 10 MB olabilir.";
        if (string.IsNullOrWhiteSpace(ad) || !Path.GetExtension(GuvenliAd(ad)).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return "Yalnızca PDF dosyası yüklenebilir.";
        }
        if (bas.Length < ImzaUzunlugu || !bas[..ImzaUzunlugu].SequenceEqual(PdfImzasi))
        {
            return "Dosya bir PDF belgesi değil (uzantısı .pdf olsa da içeriği PDF değil).";
        }
        return null;
    }

    /// <summary>
    /// Gösterim için güvenli ad: yol bölümleri atılır (C:\..\x.pdf → x.pdf), denetim karakterleri silinir, uzunluk
    /// sınırlanır. Diskte bu ad kullanılmaz.
    /// </summary>
    public static string GuvenliAd(string ad)
    {
        var son = ad.Replace('\\', '/');
        son = son[(son.LastIndexOf('/') + 1)..];

        var sb = new StringBuilder(son.Length);
        foreach (var c in son)
        {
            if (!char.IsControl(c)) sb.Append(c);
        }
        var temiz = sb.ToString().Trim();
        if (temiz.Length == 0) temiz = "belge.pdf";

        if (temiz.Length > AdEnUzun)
        {
            var uzanti = Path.GetExtension(temiz);
            if (uzanti.Length > 10) uzanti = string.Empty;
            temiz = temiz[..(AdEnUzun - uzanti.Length)] + uzanti;
        }
        return temiz;
    }
}
