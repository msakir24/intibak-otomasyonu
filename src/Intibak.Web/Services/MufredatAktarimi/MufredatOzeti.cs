using Intibak.Web.Domain;

namespace Intibak.Web.Services.MufredatAktarimi;

public sealed record YariyilToplami(byte Yariyil, decimal Kredi, decimal Akts, int DersSayisi, int SecmeliYuvaSayisi);

/// <summary>
/// Doğrulanmış müfredatın yarıyıl toplamları. Bir yarıyılın toplamı, o yarıyılın seçmeli olmayan dersleri ile seçim
/// kurallarındaki yuvaların (seçim sayısı × yuva kredisi/AKTS) toplamıdır; havuzdaki seçmeli derslerin kendisi toplama
/// girmez (öğrenci havuzdan yalnızca yuva sayısı kadar ders alır). Yuva kredisi/AKTS'si boş kural toplama 0 katar.
/// </summary>
public static class MufredatOzeti
{
    public static IReadOnlyList<YariyilToplami> YariyilToplamlari(AktarilacakMufredat mufredat)
    {
        var dersler = mufredat.Dersler.Where(d => d.Tur != DersTuru.Secmeli && d.Yariyil is not null).ToLookup(d => d.Yariyil!.Value);
        var kurallar = mufredat.SecimKurallari.ToLookup(k => k.Yariyil);

        return dersler.Select(g => g.Key).Union(kurallar.Select(g => g.Key)).Order()
            .Select(y => new YariyilToplami(
                y,
                dersler[y].Sum(d => d.Kredi) + kurallar[y].Sum(k => k.SecimSayisi * (k.YuvaKredisi ?? 0)),
                dersler[y].Sum(d => d.Akts) + kurallar[y].Sum(k => k.SecimSayisi * (k.YuvaAkts ?? 0)),
                dersler[y].Count(),
                kurallar[y].Sum(k => k.SecimSayisi)))
            .ToList();
    }
}
