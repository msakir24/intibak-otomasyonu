using Intibak.Web.Domain;

namespace Intibak.Web.Services;

public sealed record KontrolBelgesi(int Id, BelgeTuru Tur, BelgeKontrolDurumu Kontrol, string Ad);

public sealed record KontrolDersi(int Id, string Kod, HarfNotu HarfNotu, bool YabanciDil, int? IcerikBelgeId, bool MuafiyetIsteniyor,
    decimal? Akts, byte? HaftalikSaat);

public sealed record GonderimGirdisi(
    bool ProfilVar,
    bool KayitBilgileriTamam,
    MuafiyetTalebiTuru? TalepTuru,
    string? TalepGerekcesi,
    IReadOnlyList<KontrolBelgesi> Belgeler,
    IReadOnlyList<KontrolDersi> Dersler,
    bool GecerliMufredatVar);

/// <summary>
/// Başvurunun gönderilebilmesi için deterministik eksiksizlik kontrolü (Yönerge Md. 8, 9, 10). Veritabanına bağlı değildir;
/// sunucu gönderimde bunu yeniden çalıştırır (arayüzdeki liste yalnızca bilgi içindir). Eksik yoksa boş liste döner.
/// </summary>
public static class GonderimKontrolu
{
    /// <summary>
    /// Muafiyet istenen dersler. Başarısız (FF, F) derslerden muafiyet istenemez; "tüm uygun dersler" talebi başarısız
    /// olmayan bütün dersleri kapsar. Hangi derslerin gerçekten uygun olduğuna komisyon karar verir.
    /// </summary>
    public static IReadOnlyList<KontrolDersi> TalepEdilenDersler(MuafiyetTalebiTuru? talepTuru, IEnumerable<KontrolDersi> dersler) =>
        talepTuru switch
        {
            MuafiyetTalebiTuru.TumUygunDersler => dersler.Where(d => !DersKurallari.BasarisizMi(d.HarfNotu)).ToList(),
            MuafiyetTalebiTuru.SecilenDersler => dersler.Where(d => d.MuafiyetIsteniyor && !DersKurallari.BasarisizMi(d.HarfNotu)).ToList(),
            _ => [],
        };

    public static IReadOnlyList<string> Eksikler(GonderimGirdisi g)
    {
        var eksikler = new List<string>();

        // Md. 27: başvuru gönderimde geçerli müfredata bağlanır; geçerli müfredat yokken taslak doldurulabilir ama
        // gönderilemez (B6 kararı 16).
        if (!g.GecerliMufredatVar)
        {
            eksikler.Add("Bölümün geçerli müfredatı henüz tanımlanmadığı için başvurular şu an gönderilemez; taslağınız korunur.");
        }

        if (!g.ProfilVar) eksikler.Add("Profiliniz doldurulmamış.");
        if (!g.KayitBilgileriTamam) eksikler.Add("1. adım: geldiğiniz üniversite ve fakülte/program girilmemiş.");

        if (!g.Belgeler.Any(b => b.Tur == BelgeTuru.Transkript)) eksikler.Add("2. adım: transkript yüklenmemiş.");
        // Md. 8: kontrolden geçmeyen belgeyle başvuru gönderilemez. "Kontrol edilmedi" engel değildir (kullanıcı kararı).
        foreach (var b in g.Belgeler.Where(b => b.Kontrol == BelgeKontrolDurumu.Gecmedi))
        {
            eksikler.Add($"2. adım: “{b.Ad}” belgesi kontrolden geçmedi; belgeyi silip doğrusunu yükleyin.");
        }
        if (g.Dersler.Count == 0) eksikler.Add("2. adım: transkriptteki dersler girilmemiş.");
        // R8 (SÜ-Y Md. 8/3): AKTS'si olmayan derste haftalık ders saati gerekir; ders formu da aynı kuralı uygular.
        foreach (var d in g.Dersler.Where(d => !DersKurallari.AktsVeyaSaatVar(d.Akts, d.HaftalikSaat)))
        {
            eksikler.Add($"2. adım: {d.Kod} dersinde AKTS yazmıyorsa haftalık ders saatini girin.");
        }

        if (g.TalepTuru is null)
        {
            eksikler.Add("3. adım: muafiyet talebi seçilmemiş.");
            return eksikler;
        }

        var talepEdilen = TalepEdilenDersler(g.TalepTuru, g.Dersler);
        if (g.TalepTuru == MuafiyetTalebiTuru.SecilenDersler)
        {
            if (talepEdilen.Count == 0) eksikler.Add("3. adım: muafiyet istediğiniz dersleri işaretleyin.");
            if (string.IsNullOrWhiteSpace(g.TalepGerekcesi))
            {
                eksikler.Add("3. adım: seçmediğiniz derslerden neden muafiyet istemediğinizi yazın.");
            }
        }
        else if (g.Dersler.Count > 0 && talepEdilen.Count == 0)
        {
            eksikler.Add("3. adım: muafiyet istenebilecek (başarısız olmayan) ders yok.");
        }

        // Md. 8: muafiyet istenen her dersin içeriği yüklenen belgelerde bulunmalı; Md. 9: yabancı dilde alınan derste onaylı Türkçe içerik.
        var belgeler = g.Belgeler.ToDictionary(b => b.Id);
        foreach (var d in talepEdilen)
        {
            if (d.IcerikBelgeId is not { } id || !belgeler.TryGetValue(id, out var belge)
                || belge.Tur is not (BelgeTuru.DersIcerigi or BelgeTuru.OnayliTurkceIcerik))
            {
                eksikler.Add($"{d.Kod}: içerik belgesi seçilmemiş.");
            }
            else if (d.YabanciDil && belge.Tur != BelgeTuru.OnayliTurkceIcerik)
            {
                eksikler.Add($"{d.Kod}: yabancı dilde alındığı için onaylı Türkçe içerik belgesi seçilmeli.");
            }
        }

        return eksikler;
    }
}
