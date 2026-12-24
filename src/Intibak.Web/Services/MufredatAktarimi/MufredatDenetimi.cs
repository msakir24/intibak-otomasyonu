using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.MufredatAktarimi;

public sealed record MufredatDenetimRaporu(
    int MufredatId,
    string Ad,
    bool Gecerli,
    int Ders,
    int Zorunlu,
    int OrtakZorunlu,
    int Secmeli,
    int Havuz,
    int SecimKurali,
    int HavuzDersi,
    int KaynakFarki,
    int TekrarlananKod,
    int HavuzsuzSecmeli,
    int HavuzdakiZorunlu,
    int YariyilAraligiDisinda,
    int IcerikAlinmadi,
    IReadOnlyList<(byte Yariyil, decimal Kredi, decimal Akts)> YariyilToplamlari)
{
    /// <summary>Tekrarlanan kod, ilişki hatası ve yarıyıl dışı kayıt yoksa true.</summary>
    public bool Tutarli => TekrarlananKod == 0 && HavuzsuzSecmeli == 0 && HavuzdakiZorunlu == 0 && YariyilAraligiDisinda == 0;
}

/// <summary>
/// Kaydedilmiş bir müfredatı veritabanından okuyarak denetler (yalnızca okuma). Sayılar ve toplamlar dosyadan değil,
/// tablolardan hesaplanır; böylece aktarımın gerçekte ne yazdığı görülür.
/// </summary>
public static class MufredatDenetimi
{
    public static async Task<MufredatDenetimRaporu?> RaporAsync(IntibakDbContext db, string ad, CancellationToken iptal = default)
    {
        var m = await db.Mufredatlar.AsNoTracking().SingleOrDefaultAsync(x => x.Ad == ad, iptal);
        if (m is null) return null;

        var dersler = await db.Dersler.AsNoTracking().Where(d => d.MufredatId == m.Id)
            .Select(d => new { d.Id, d.Kod, d.Tur, d.Yariyil, d.Kredi, d.Akts, d.IcerikDurumu }).ToListAsync(iptal);
        var havuzIdleri = await db.SecmeliHavuzlar.AsNoTracking().Where(h => h.MufredatId == m.Id).Select(h => h.Id).ToListAsync(iptal);
        var kurallar = await db.HavuzSecimKurallari.AsNoTracking().Where(k => havuzIdleri.Contains(k.SecmeliHavuzId))
            .Select(k => new { k.Yariyil, k.SecimSayisi, k.YuvaKredisi, k.YuvaAkts }).ToListAsync(iptal);
        var baglantilar = await db.HavuzDersleri.AsNoTracking().Where(b => havuzIdleri.Contains(b.SecmeliHavuzId))
            .Select(b => b.DersId).ToListAsync(iptal);
        var dersIdleri = dersler.Select(d => d.Id).ToList();
        var farkSayisi = await db.DersKaynakFarklari.CountAsync(f => dersIdleri.Contains(f.DersId), iptal);

        var bagliDersler = baglantilar.ToHashSet();
        var turler = dersler.ToDictionary(d => d.Id, d => d.Tur);
        var toplamlar = dersler.Where(d => d.Tur != DersTuru.Secmeli && d.Yariyil is not null).Select(d => d.Yariyil!.Value)
            .Union(kurallar.Select(k => k.Yariyil)).Order()
            .Select(y => (y,
                dersler.Where(d => d.Tur != DersTuru.Secmeli && d.Yariyil == y).Sum(d => d.Kredi)
                    + kurallar.Where(k => k.Yariyil == y).Sum(k => k.SecimSayisi * (k.YuvaKredisi ?? 0)),
                dersler.Where(d => d.Tur != DersTuru.Secmeli && d.Yariyil == y).Sum(d => d.Akts)
                    + kurallar.Where(k => k.Yariyil == y).Sum(k => k.SecimSayisi * (k.YuvaAkts ?? 0))))
            .ToList();

        return new MufredatDenetimRaporu(
            m.Id, m.Ad, m.Gecerli,
            dersler.Count,
            dersler.Count(d => d.Tur == DersTuru.Zorunlu),
            dersler.Count(d => d.Tur == DersTuru.OrtakZorunlu),
            dersler.Count(d => d.Tur == DersTuru.Secmeli),
            havuzIdleri.Count,
            kurallar.Count,
            baglantilar.Count,
            farkSayisi,
            dersler.Count - dersler.Select(d => d.Kod).Distinct(TurkceKarsilastirma.Karsilastirici).Count(),
            dersler.Count(d => d.Tur == DersTuru.Secmeli && !bagliDersler.Contains(d.Id)),
            baglantilar.Count(id => !turler.TryGetValue(id, out var t) || t != DersTuru.Secmeli),
            dersler.Count(d => d.Yariyil is { } y && !MufredatKurallari.YariyilGecerliMi(y)),
            dersler.Count(d => d.IcerikDurumu == IcerikDurumu.Alinmadi),
            toplamlar);
    }
}
