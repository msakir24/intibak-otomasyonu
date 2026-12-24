using Intibak.Web.Domain;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>Bir ders kartı için komisyonun girdiği görüş. <paramref name="Gorus"/> boşsa kart henüz değerlendirilmemiştir.</summary>
public sealed record KartGorusu(int KartId, YazOkuluGorusu? Gorus, string? Gerekce, bool IcerikEsdegerligiDegerlendirildi);

/// <summary>Komisyon görüşünün ve sonuç yayınının deterministik kuralları (Yönerge Md. 19–20); veritabanına bağlı değildir.</summary>
public static class YazOkuluGorusKurallari
{
    public const int GerekceEnUzun = 1000;

    public const string Bulunamadi = "Başvuru bulunamadı veya henüz gönderilmemiş.";
    public const string Yayinlandi = "Sonuçlar yayınlandığı için görüş değiştirilemez.";
    public const string Cakisma = "Başvuru bu sırada başka bir üye tarafından değiştirildi. Sayfayı yenileyip yeniden deneyin.";
    public const string TamamlanmisGorus = "Görüşler tamamlanmış. Değiştirmek için önce yeniden açın.";

    /// <summary>Görüş girilebilmesi için başvurunun durumu. Engel yoksa null.</summary>
    public static string? DuzenlemeEngeli(YazOkuluBasvurusu b) =>
        b.Durum == YazOkuluBasvuruDurumu.Taslak ? Bulunamadi
        : b.Donem.SonucYayinlanmaZamani is not null ? Yayinlandi
        : b.Durum == YazOkuluBasvuruDurumu.GorusTamamlandi ? TamamlanmisGorus
        : null;

    /// <summary>
    /// Y19.1: yalnızca "Uygun" / "Uygun değil". Gerekçe "Uygun değil"de zorunlu (Karar Y-7, geçici); "Uygun"da içerik
    /// eşdeğerliğinin değerlendirildiği işaretlenmelidir (Karar Y-16, geçici). Görüşsüz kart ara kayıtta kabul edilir.
    /// </summary>
    public static IReadOnlyList<string> Hatalar(string dersKodu, KartGorusu g, YazOkuluKuralAyarlari ayar)
    {
        var hatalar = new List<string>();
        if (g.Gorus is { } gorus && !Enum.IsDefined(gorus)) hatalar.Add($"{dersKodu}: görüşü listeden seçin.");
        if (g.Gorus == YazOkuluGorusu.UygunDegil && string.IsNullOrWhiteSpace(g.Gerekce))
            hatalar.Add($"{dersKodu}: “Uygun değil” görüşü için gerekçe girin.");
        if (g.Gorus == YazOkuluGorusu.Uygun && ayar.IcerikOnayiZorunlu && !g.IcerikEsdegerligiDegerlendirildi)
            hatalar.Add($"{dersKodu}: “Uygun” görüşü için içerik eşdeğerliğinin değerlendirildiğini işaretleyin.");
        if (g.Gerekce?.Trim().Length > GerekceEnUzun) hatalar.Add($"{dersKodu}: gerekçe en fazla {GerekceEnUzun} karakter olabilir.");
        return hatalar;
    }

    /// <summary>
    /// Görüşleri başvurunun kartlarına uygular. Tek bir hata varsa hiçbir kart değişmez. Yalnızca gerçekten değişen kartların
    /// kimliği döner; aynı görüşü yeniden kaydetmek görüşü gireni ve zamanını değiştirmez.
    /// </summary>
    public static (IReadOnlyList<string> Hatalar, IReadOnlyList<int> Degisenler) Uygula(YazOkuluBasvurusu b, IReadOnlyList<KartGorusu> gorusler,
        string kullaniciId, DateTime simdiUtc, YazOkuluKuralAyarlari ayar)
    {
        if (DuzenlemeEngeli(b) is { } engel) return ([engel], []);
        var kartlar = b.Kartlar.ToDictionary(k => k.Id);
        if (gorusler.Select(g => g.KartId).Distinct().Count() != gorusler.Count || gorusler.Any(g => !kartlar.ContainsKey(g.KartId)))
            return (["Ders kartı bu başvuruda bulunamadı."], []);
        var hatalar = gorusler.SelectMany(g => Hatalar(kartlar[g.KartId].DersKodu, g, ayar)).ToList();
        if (hatalar.Count > 0) return (hatalar, []);

        var degisenler = new List<int>();
        foreach (var g in gorusler)
        {
            var kart = kartlar[g.KartId];
            var gerekce = g.Gorus is null || string.IsNullOrWhiteSpace(g.Gerekce) ? null : g.Gerekce.Trim();
            var icerik = g.Gorus is not null && g.IcerikEsdegerligiDegerlendirildi;
            if (kart.Gorus == g.Gorus && kart.Gerekce == gerekce && kart.IcerikEsdegerligiDegerlendirildi == icerik) continue;

            kart.Gorus = g.Gorus;
            kart.Gerekce = gerekce;
            kart.IcerikEsdegerligiDegerlendirildi = icerik;
            kart.GorusGirenKullaniciId = g.Gorus is null ? null : kullaniciId;
            kart.GorusZamani = g.Gorus is null ? null : simdiUtc;
            degisenler.Add(kart.Id);
        }
        return ([], degisenler);
    }

    /// <summary>Y19.3: bütün kartlarda görüş yoksa değerlendirme tamamlanamaz.</summary>
    public static IReadOnlyList<string> TamamlamaEngelleri(YazOkuluBasvurusu b) =>
        DuzenlemeEngeli(b) is { } engel ? [engel]
        : b.Kartlar.OrderBy(k => k.Sira).Where(k => k.Gorus is null).Select(k => $"{k.DersKodu}: görüş seçilmemiş.").ToList();

    /// <summary>Y19.5: yalnızca tamamlanmış ve sonucu yayınlanmamış değerlendirme yeniden açılır.</summary>
    public static string? YenidenAcmaEngeli(YazOkuluBasvurusu b) =>
        b.Donem.SonucYayinlanmaZamani is not null ? Yayinlandi
        : b.Durum == YazOkuluBasvuruDurumu.Taslak ? Bulunamadi
        : b.Durum == YazOkuluBasvuruDurumu.GorusTamamlandi ? null
        : "Görüşler henüz tamamlanmamış.";

    /// <summary>
    /// Y19.2: "Uygun değil" için gerekçe önerisi; önce kartın, sonra başvuru genelinin ilk uyuşmazlığı. Uyuşmazlık yoksa null.
    /// </summary>
    public static string? GerekceOnerisi(BasvuruKontrolleri kontroller, int kartId) =>
        kontroller.KartinKontrolleri(kartId).Concat(kontroller.Genel)
            .FirstOrDefault(k => k.Sonuc == KontrolSonucu.Uyusmazlik)?.Aciklama;

    /// <summary>Y20.2: görüş ve gerekçe öğrenciye yalnızca yayından sonra gösterilir.</summary>
    public static bool OgrenciyeGorunurMu(YazOkuluBasvurusu b) =>
        b.Donem.SonucYayinlanmaZamani is not null && b.Durum == YazOkuluBasvuruDurumu.GorusTamamlandi;

    /// <summary>Öğrenciye gösterilen durum; komisyonun ara aşamaları gösterilmez.</summary>
    public static string OgrenciyeDurum(YazOkuluBasvurusu b) =>
        b.Durum == YazOkuluBasvuruDurumu.Taslak ? "Taslak"
        : OgrenciyeGorunurMu(b) ? "Ön değerlendirme sonuçlandı"
        : "Gönderildi, değerlendiriliyor";

    /// <summary>
    /// Y20.1: gönderilmiş bütün başvurular değerlendirilmeden sonuç yayınlanamaz. Taslaklar sayılmaz; yayın için dönem
    /// kapatılmış olmalıdır, yoksa kontrolden sonra yeni başvuru gelebilirdi (Karar Y-8, geçici).
    /// </summary>
    public static IReadOnlyList<string> YayinEngelleri(YazOkuluDonemi donem, IReadOnlyCollection<YazOkuluBasvuruDurumu> basvurular)
    {
        if (donem.SonucYayinlanmaZamani is not null) return ["Bu dönemin sonuçları zaten yayınlandı."];

        var engeller = new List<string>();
        if (donem.Acik) engeller.Add("Sonuçları yayınlamadan önce başvuru dönemini kapatın.");
        var bekleyen = basvurular.Count(d => d == YazOkuluBasvuruDurumu.Gonderildi);
        if (bekleyen > 0) engeller.Add($"{bekleyen} başvurunun değerlendirmesi tamamlanmamış.");
        else if (basvurular.All(d => d != YazOkuluBasvuruDurumu.GorusTamamlandi)) engeller.Add("Bu dönemde yayınlanacak başvuru yok.");
        return engeller;
    }
}
