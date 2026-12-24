using Intibak.Web.Domain;

namespace Intibak.Web.Services.Komisyon;

/// <summary>
/// Sıralamadaki bir bölüm dersi ve onunla yapılacak eşleştirmenin kural kontrolü. <see cref="Uyarilar"/> boşsa kurallarda
/// engel bulunmamıştır; içeriğin eşdeğer olduğu anlamına gelmez.
/// </summary>
public sealed record OneriAdayi(Ders Ders, IReadOnlyList<string> Uyarilar, MuafiyetKarari? NotOnerisi);

/// <summary>Bir dersin iki bölüm dersine sayılması (1:2) için AKTS'si yeten iki aday.</summary>
public sealed record OneriCifti(Ders Birinci, Ders Ikinci);

/// <summary>
/// Komisyona gösterilen eşleştirme önerisi (AŞ9.3). Sıra modelden, kontroller <see cref="IntibakKurallari"/>'ndan gelir;
/// ikisi birbirini değiştirmez (kural uyarısı olan aday sıradan düşürülmez). Hiçbir şey kaydetmez ve karar vermez.
/// </summary>
public sealed record EslestirmeOnerisi(IReadOnlyList<TranskriptDersi> Kaynaklar, IReadOnlyList<OneriAdayi> Adaylar,
    IReadOnlyList<OneriCifti> Ciftler)
{
    public const int EnFazlaCift = 3;

    /// <param name="siralama">Modelin sıraladığı bölüm dersleri, en yakından başlayarak.</param>
    /// <param name="muafAkts">Başvuruda şu ana kadar muaf sayılan AKTS.</param>
    /// <param name="sinir">%50 sınırı; sınır yoksa boş.</param>
    public static EslestirmeOnerisi Olustur(IReadOnlyList<TranskriptDersi> kaynaklar, IReadOnlyList<Ders> siralama,
        decimal muafAkts, decimal? sinir)
    {
        var kaynakDersler = kaynaklar.Select(DegerlendirmeVerisi.Kaynak).ToList();
        DegerlendirmeSatiri Satir(params Ders[] hedefler) => new(kaynakDersler, hedefler.Select(DegerlendirmeVerisi.Hedef).ToList(), null);
        bool SiniriAsar(decimal akts) => sinir is { } s && muafAkts + akts > s;

        var adaylar = siralama.Select(ders =>
        {
            var satir = Satir(ders);
            List<string> uyarilar = [.. IntibakKurallari.Uyarilar(satir)];
            if (SiniriAsar(ders.Akts)) uyarilar.Add("Muaf sayılırsa %50 AKTS sınırı aşılır");
            return new OneriAdayi(ders, uyarilar, IntibakKurallari.NotOnerisi(satir));
        }).ToList();

        // 1:2 yalnızca tek kaynakta mümkündür. Kural uyarısı olmaması yetmez: ortak zorunlu derslerde AKTS aranmadığı için
        // ilgisiz çiftler çıkmasın diye kaynağın AKTS'si iki dersin toplamını karşılamalıdır.
        var ciftler = kaynaklar is [{ Akts: { } kaynakAkts }]
            ? siralama.SelectMany((a, i) => siralama.Skip(i + 1).Select(b => new OneriCifti(a, b)))
                .Where(c => c.Birinci.Akts + c.Ikinci.Akts <= kaynakAkts)
                .Where(c => IntibakKurallari.Uyarilar(Satir(c.Birinci, c.Ikinci)).Count == 0)
                .Where(c => !SiniriAsar(c.Birinci.Akts + c.Ikinci.Akts))
                .Take(EnFazlaCift).ToList()
            : [];

        return new EslestirmeOnerisi(kaynaklar, adaylar, ciftler);
    }
}
