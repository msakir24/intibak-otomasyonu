using System.Globalization;
using Intibak.Web.Domain;

namespace Intibak.Web.Services.Komisyon;

/// <summary>
/// Başvurunun komisyon için özeti ve komisyon notu taslağı (AŞ9.6). Yalnızca kayıtlı alanlardan ve
/// <see cref="IntibakKurallari"/>'ndan, sabit kalıplarla üretilir; model kullanılmaz ve hiçbir şey kaydedilmez.
/// </summary>
/// <param name="KontrolEdilecekler">Komisyonun bakması gereken, kayıtlardan çıkan durumlar.</param>
public sealed record BasvuruOzeti(int TalepEdilen, int Eslestirilen, int Muaf, int MuafDegil, int Kararsiz,
    IReadOnlyList<string> KontrolEdilecekler)
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public int Bekleyen => TalepEdilen - Eslestirilen;

    public static BasvuruOzeti Olustur(MuafiyetBasvurusu basvuru)
    {
        var talep = DegerlendirmeVerisi.TalepEdilenDersler(basvuru.TalepTuru, basvuru.TranskriptDersleri);
        var satirlar = Satirlar(basvuru);
        var eslesen = satirlar.SelectMany(s => s.Satir.Kaynaklar).Select(k => k.TranskriptDersiId).ToHashSet();

        var kontrol = new List<string>();
        foreach (var d in talep)
        {
            // Eşleştirilen derslerin not ve AKTS uyarıları kendi eşleştirmesinde gösterilir; burada yalnızca bekleyenler.
            if (!eslesen.Contains(d.Id))
            {
                if (IntibakKurallari.CcAltindaMi(d.HarfNotu)) kontrol.Add($"{d.Kod}: not {d.HarfNotu}, CC altında; yalnızca “Muaf değil” kararı verilebilir (SÜ-Y Md. 8/1).");
                if (d.Akts is null && d.HaftalikSaat is null) kontrol.Add($"{d.Kod}: transkriptte AKTS ve haftalık saat yok.");
            }
            if (d.IcerikBelgeId is null) kontrol.Add($"{d.Kod}: içerik belgesi seçilmemiş.");
            else if (d.YabanciDil) kontrol.Add($"{d.Kod}: yabancı dilde alınmış; onaylı Türkçe içeriği kontrol edin.");
        }
        foreach (var (sira, satir) in satirlar)
        {
            var uyariVar = IntibakKurallari.Uyarilar(satir).Count > 0;
            if (satir.Karar is { } karar && karar != MuafiyetKarari.MuafDegil && uyariVar)
                kontrol.Add($"Eşleştirme {sira}: kural uyarısı varken muaf kararı verilmiş; dayanağını nota yazın.");
            if (satir.Karar == MuafiyetKarari.MuafDegil && !uyariVar && satir.Hedefler.Count > 0)
                kontrol.Add($"Eşleştirme {sira}: “Muaf değil” kararının nedeni kayıtlardan çıkmıyor; nota yazın.");
        }

        return new BasvuruOzeti(talep.Count, talep.Count(d => eslesen.Contains(d.Id)),
            satirlar.Count(s => s.Satir.Karar is { } k && k != MuafiyetKarari.MuafDegil),
            satirlar.Count(s => s.Satir.Karar == MuafiyetKarari.MuafDegil),
            satirlar.Count(s => s.Satir.Karar is null), kontrol);
    }

    /// <summary>
    /// Kararı verilmiş eşleştirmelerin dayanakları; satır başına bir eşleştirme. Kararsız eşleştirme yazılmaz.
    /// <paramref name="mevcutNot"/> korunur, taslak sonuna eklenir. Not sınırına sığmayan satırlar bütün olarak bırakılır
    /// ve sayısı yazılır.
    /// </summary>
    /// <returns>Kararı verilmiş eşleştirme yoksa <c>null</c>.</returns>
    public static string? NotTaslagi(MuafiyetBasvurusu basvuru, string? mevcutNot = null)
    {
        var satirlar = Satirlar(basvuru).Where(s => s.Satir.Karar is not null).Select(s => NotSatiri(s.Satir)).ToList();
        if (satirlar.Count == 0) return null;

        var bas = string.IsNullOrWhiteSpace(mevcutNot) ? "" : mevcutNot.ReplaceLineEndings("\n").Trim() + "\n\n";
        for (var alinan = satirlar.Count; alinan > 0; alinan--)
        {
            var son = alinan == satirlar.Count ? "" : $"\nNota sığmayan eşleştirme: {satirlar.Count - alinan}.";
            var metin = bas + string.Join("\n", satirlar.Take(alinan)) + son;
            // Tarayıcı satır sonunu iki karakter gönderir; sunucudaki sınır buna göre hesaplanır.
            if (metin.Length + metin.Count(c => c == '\n') <= KomisyonIslemKurallari.KomisyonNotuEnUzun) return metin;
        }
        return bas.Length == 0 ? null : bas.TrimEnd();
    }

    private static List<(int Sira, DegerlendirmeSatiri Satir)> Satirlar(MuafiyetBasvurusu basvuru) =>
        basvuru.Eslestirmeler.OrderBy(e => e.Sira).ThenBy(e => e.Id).Select(e => (e.Sira, DegerlendirmeVerisi.Satir(e))).ToList();

    private static string NotSatiri(DegerlendirmeSatiri satir)
    {
        var kaynak = string.Join(" + ", satir.Kaynaklar.Select(k => k.Kod));
        var karar = IntibakKurallari.KararAdi(satir.Karar!.Value);
        if (satir.Hedefler.Count == 0) return $"{kaynak}: {karar}; müfredatta karşılığı bulunmadı.";

        var bas = $"{kaynak} → {string.Join(" + ", satir.Hedefler.Select(h => h.Kod))}: {karar}";
        var dayanak = IntibakKurallari.Uyarilar(satir).ToList();
        if (dayanak.Count == 0 && satir.Karar != MuafiyetKarari.MuafDegil) dayanak.AddRange(MuafDayanagi(satir));
        return dayanak.Count == 0 ? bas + "." : $"{bas}; {string.Join("; ", dayanak)}.";
    }

    // Kural uyarısı olmayan muaf satırda AKTS (yoksa saat) karşılaştırması ve uygulanan istisna.
    private static IEnumerable<string> MuafDayanagi(DegerlendirmeSatiri satir)
    {
        if (IntibakKurallari.HepsiOrtakZorunluMu(satir.Hedefler))
        {
            yield return "ortak zorunlu ders, AKTS aranmadı (SÜ-Y Md. 7/1)";
            yield break;
        }
        if (satir.Kaynaklar.All(k => k.Akts is not null))
        {
            var kaynak = satir.Kaynaklar.Sum(k => k.Akts!.Value);
            var hedef = satir.Hedefler.Sum(h => h.Akts);
            yield return $"alınan {Sayi(kaynak)} AKTS, bölüm dersi {Sayi(hedef)} AKTS";
            // Uyarı üretmeyen eksik yalnızca 1:1'deki izinli farktır.
            if (hedef > kaynak) yield return $"{Sayi(hedef - kaynak)} AKTS eksik izinli sınırda (SÜ-Y Md. 8/3)";
        }
        else
        {
            yield return $"AKTS yok, haftalık saat {satir.Kaynaklar.Sum(k => k.HaftalikSaat)}, bölüm dersi {satir.Hedefler.Sum(h => h.HaftalikSaat)} (SÜ-Y Md. 8/3)";
        }
    }

    private static string Sayi(decimal d) => d.ToString("0.##", Tr);
}
