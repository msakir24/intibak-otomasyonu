using Intibak.Web.Domain;

namespace Intibak.Web.Services.Komisyon;

/// <summary>
/// Saklanan değerlendirme verisini (eşleştirmeler, transkript dersleri) <see cref="IntibakKurallari"/> ve
/// <see cref="EslestirmeDogrulamasi"/> girdilerine çevirir. Veritabanına bağlı değildir; çağıran, gezinme özelliklerini
/// (eşleştirmenin kaynak/hedef dersleri, başvurunun transkript dersleri ve eşleştirmeleri) yüklemiş olmalıdır.
/// </summary>
public static class DegerlendirmeVerisi
{
    public static KaynakDers Kaynak(TranskriptDersi d) => new(d.Id, d.Kod, d.HarfNotu, d.Akts, d.HaftalikSaat);

    /// <summary>Haftalık saat teorik + uygulama saatidir; ikisinden biri bilinmiyorsa boş kalır, tahmin edilmez (R8).</summary>
    public static HedefDers Hedef(Ders d) => new(d.Id, d.Kod, d.Akts, d.Tur,
        d.TeorikSaat is { } t && d.UygulamaSaat is { } u ? t + u : null);

    public static DegerlendirmeSatiri Satir(Eslestirme e) => new(
        e.Kaynaklar.Select(k => k.TranskriptDersi).OrderBy(d => d.Sira).ThenBy(d => d.Id).Select(Kaynak).ToList(),
        e.Hedefler.Select(h => h.Ders).OrderBy(d => d.Id).Select(Hedef).ToList(),
        e.Karar);

    public static IReadOnlyList<DegerlendirmeSatiri> Satirlar(IEnumerable<Eslestirme> eslestirmeler) =>
        eslestirmeler.OrderBy(e => e.Sira).ThenBy(e => e.Id).Select(Satir).ToList();

    /// <summary>Muafiyet talep edilen dersler; gönderim kontrolüyle aynı kural (<see cref="GonderimKontrolu.TalepEdilenDersler"/>).</summary>
    public static IReadOnlyList<TranskriptDersi> TalepEdilenDersler(MuafiyetTalebiTuru? talepTuru, IEnumerable<TranskriptDersi> dersler)
    {
        var liste = dersler.OrderBy(d => d.Sira).ThenBy(d => d.Id).ToList();
        var talepEdilen = GonderimKontrolu.TalepEdilenDersler(talepTuru,
                liste.Select(d => new KontrolDersi(d.Id, d.Kod, d.HarfNotu, d.YabanciDil, d.IcerikBelgeId, d.MuafiyetIsteniyor,
                    d.Akts, d.HaftalikSaat)))
            .Select(d => d.Id).ToHashSet();
        return liste.Where(d => talepEdilen.Contains(d.Id)).ToList();
    }

    /// <summary>
    /// Eşleştirme doğrulamasının bağlamı. <paramref name="haricEslestirmeId"/> değiştirilen eşleştirmedir; onun kendi
    /// kaynak ve hedefleri "başka eşleştirmede kullanılmış" sayılmaz.
    /// </summary>
    public static EslestirmeBaglami Baglam(MuafiyetBasvurusu basvuru, IReadOnlyDictionary<int, string> mufredatDersleri, int? haricEslestirmeId)
    {
        var digerleri = basvuru.Eslestirmeler.Where(e => e.Id != haricEslestirmeId).ToList();
        return new EslestirmeBaglami(
            TalepEdilenDersler(basvuru.TalepTuru, basvuru.TranskriptDersleri).Select(d => d.Id).ToHashSet(),
            basvuru.TranskriptDersleri.ToDictionary(d => d.Id, d => d.Kod),
            mufredatDersleri,
            digerleri.SelectMany(e => e.Kaynaklar).Select(k => k.TranskriptDersiId).ToHashSet(),
            digerleri.SelectMany(e => e.Hedefler).Select(h => h.DersId).ToHashSet());
    }
}
