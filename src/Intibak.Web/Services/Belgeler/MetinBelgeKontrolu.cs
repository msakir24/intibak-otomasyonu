using System.Globalization;
using System.Text;
using Intibak.Web.Domain;
using UglyToad.PdfPig;

namespace Intibak.Web.Services.Belgeler;

/// <summary>
/// PDF metnine bakarak belgenin beklenen türde ve başvurana ait olup olmadığını kontrol eder (AŞ9.5). Kurum içinde çalışır.
/// Başvuruyu <b>engellemez</b>: yanlış alarmda öğrencinin çıkış yolu olmadığından sorun bulunursa yalnızca uyarı notu
/// yazılır (durum "kontrol edilmedi" kalır) ve komisyon elle inceler. Metin içermeyen (taranmış) belge değerlendirilmez.
/// </summary>
public sealed class MetinBelgeKontrolu : IBelgeKontrolu
{
    public const string UyariOneki = "Uyarı: ";
    private const int EnFazlaSayfa = 15;
    private const int EnAzHarf = 80;

    public Task<(BelgeKontrolDurumu Durum, string? Not)> KontrolEtAsync(BelgeTuru tur, Stream icerik,
        CancellationToken iptal = default, string? sahibi = null)
    {
        string metin;
        try
        {
            using var bellek = new MemoryStream();
            icerik.CopyTo(bellek);
            using var pdf = PdfDocument.Open(bellek.ToArray());
            var sozcukler = new StringBuilder();
            for (var i = 1; i <= Math.Min(pdf.NumberOfPages, EnFazlaSayfa); i++)
            {
                iptal.ThrowIfCancellationRequested();
                foreach (var sozcuk in pdf.GetPage(i).GetWords()) sozcukler.Append(sozcuk.Text).Append(' ');
            }
            metin = sozcukler.ToString();
        }
        catch (Exception hata) when (hata is not OperationCanceledException)
        {
            // Resim dosyası, bozuk veya şifreli PDF: karar komisyona kalır.
            return Sonuc(BelgeKontrolDurumu.KontrolEdilmedi, "Belgenin metni okunamadı; komisyon elle inceler.");
        }

        return Degerlendir(tur, metin, sahibi) switch
        {
            null => Sonuc(BelgeKontrolDurumu.KontrolEdilmedi, "Belgede okunabilir metin yok; komisyon elle inceler."),
            [] => Sonuc(BelgeKontrolDurumu.Gecti, "Belge metni beklenen türle uyuşuyor; komisyon ayrıca inceler."),
            var sorunlar => Sonuc(BelgeKontrolDurumu.KontrolEdilmedi, UyariOneki + string.Join(" ", sorunlar)),
        };
    }

    private static Task<(BelgeKontrolDurumu, string?)> Sonuc(BelgeKontrolDurumu durum, string not) =>
        Task.FromResult<(BelgeKontrolDurumu, string?)>((durum, not));

    /// <summary>Metin yetersizse <c>null</c>; sorun yoksa boş liste; aksi halde kullanıcıya gösterilecek cümleler.</summary>
    public static IReadOnlyList<string>? Degerlendir(BelgeTuru tur, string metin, string? sahibi)
    {
        var duz = Sadelestir(metin);
        if (duz.Count(char.IsLetter) < EnAzHarf) return null;

        var sorunlar = new List<string>();
        var turUygun = tur switch
        {
            BelgeTuru.Transkript => Gecer(duz, "TRANSKRIPT", "TRANSCRIPT", "NOT DURUM", "NOT DOKUM", "NOT CIZELGESI")
                || (Gecer(duz, "AKTS", "ECTS") && Gecer(duz, "ORTALAMA", "GANO", "AGNO", "GPA")),
            BelgeTuru.DersIcerigi or BelgeTuru.OnayliTurkceIcerik =>
                Gecer(duz, "DERS", "COURSE") && Gecer(duz, "ICERIK", "ICERIG", "AKTS", "ECTS", "KREDI", "HAFTA", "CONTENT", "SYLLABUS"),
            _ => true,
        };
        if (!turUygun) sorunlar.Add($"Belge “{BelgeKurallari.Ad(tur)}” gibi görünmüyor.");

        // Ders içeriği kişiye özel değildir.
        if (tur is BelgeTuru.Transkript or BelgeTuru.Dilekce && !string.IsNullOrWhiteSpace(sahibi))
        {
            var sozcukler = duz.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
            var ad = Sadelestir(sahibi).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (!ad.All(sozcukler.Contains)) sorunlar.Add("Belgede adınız ve soyadınız bulunamadı.");
        }

        return sorunlar;
    }

    private static bool Gecer(string metin, params string[] ifadeler) =>
        ifadeler.Any(i => metin.Contains(i, StringComparison.Ordinal));

    /// <summary>Türkçe büyük harfe çevirir, aksanları atar, harf ve rakam dışını boşluk yapar (PDF'te aksan kaybolabilir).</summary>
    private static string Sadelestir(string metin)
    {
        var sonuc = new StringBuilder(metin.Length);
        var bosluk = false;
        foreach (var c in metin.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c))
            {
                if (bosluk && sonuc.Length > 0) sonuc.Append(' ');
                bosluk = false;
                sonuc.Append(c is 'ı' or 'i' ? 'I' : char.ToUpperInvariant(c));
            }
            else bosluk = true;
        }
        return sonuc.ToString();
    }
}
