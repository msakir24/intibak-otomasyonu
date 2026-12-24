using Intibak.Web.Domain;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services;

/// <summary>
/// Yüklenmiş müfredat varlıklarından öğrenci müfredat sayfasının modelini kurar. Veritabanına bağlı değildir; testler
/// gerçek müfredat dosyalarından kurulan varlıklarla çağırır. Kaynak farkları bilerek modele alınmaz: yönetimin
/// inceleyeceği kaynak verisidir, öğrenciye akademik karar gibi gösterilmez.
/// </summary>
public static class MufredatGorunumu
{
    public static string TurAdi(DersTuru tur) => tur switch
    {
        DersTuru.Zorunlu => "Zorunlu",
        DersTuru.OrtakZorunlu => "Ortak zorunlu",
        _ => "Seçmeli",
    };

    public static string IcerikDurumuAdi(IcerikDurumu durum) => durum switch
    {
        IcerikDurumu.Mevcut => "İçerik",
        IcerikDurumu.Eksik => "İçerik (eksik)",
        IcerikDurumu.Yok => "Kaynakta yok",
        _ => "Henüz eklenmedi",
    };

    public static MufredatDersiSatiri Satir(Ders d, IReadOnlyDictionary<int, string> diller) => new(
        d.Id, d.Kod, d.Ad, d.Tur, TurAdi(d.Tur), d.TeorikSaat, d.UygulamaSaat, d.Kredi, d.Akts,
        diller.GetValueOrDefault(d.OgretimDiliId, ""), d.IcerikDurumu);

    /// <param name="mufredat">Dersleri, havuzları, havuzların seçim kuralları ve havuz–ders bağlantıları yüklü müfredat.</param>
    /// <param name="diller">Öğretim dili kimliği → adı.</param>
    /// <param name="havuzTurleri">Havuz türü kimliği → adı.</param>
    public static MufredatViewModel Olustur(Mufredat mufredat, IReadOnlyDictionary<int, string> diller,
        IReadOnlyDictionary<int, string> havuzTurleri)
    {
        ArgumentNullException.ThrowIfNull(mufredat);

        var havuzdakiDersler = mufredat.SecmeliHavuzlar.SelectMany(h => h.HavuzDersleri).Select(b => b.Ders).ToHashSet();
        var siraliDersler = mufredat.Dersler.OrderBy(d => d.Sira ?? int.MaxValue).ThenBy(d => d.Kod, StringComparer.Ordinal).ToList();

        // Havuz, ilk seçim kuralının yarıyılında gösterilir; kuralı olmayan havuz, derslerinin yarıyılında.
        byte? HavuzYariyili(SecmeliHavuz h) =>
            h.SecimKurallari.OrderBy(k => k.Yariyil).FirstOrDefault()?.Yariyil
            ?? h.HavuzDersleri.Select(b => b.Ders.Yariyil).Where(y => y is not null).Min();

        var havuzlar = mufredat.SecmeliHavuzlar
            .Select(h => (Yariyil: HavuzYariyili(h), Havuz: h))
            .ToList();

        var yariyillar = siraliDersler.Select(d => d.Yariyil)
            .Concat(havuzlar.Select(h => h.Yariyil))
            .Concat(mufredat.SecmeliHavuzlar.SelectMany(h => h.SecimKurallari).Select(k => (byte?)k.Yariyil))
            .Where(y => y is not null).Select(y => y!.Value).Distinct().Order();

        var model = yariyillar.Select(y => new YariyilGorunumu(
            y,
            // Havuzdaki dersler yarıyıl tablosunda değil, havuzlarında gösterilir (toplama yuva olarak girer).
            siraliDersler.Where(d => d.Yariyil == y && !havuzdakiDersler.Contains(d)).Select(d => Satir(d, diller)).ToList(),
            mufredat.SecmeliHavuzlar
                .SelectMany(h => h.SecimKurallari.Where(k => k.Yariyil == y).Select(k => (h, k)))
                .OrderBy(x => x.k.Sira)
                .Select(x => new SecmeliYuvaSatiri(x.h.Kod, x.h.Ad, havuzTurleri.GetValueOrDefault(x.h.HavuzTuruId, ""),
                    x.k.SecimSayisi, x.k.YuvaKredisi, x.k.YuvaAkts))
                .ToList(),
            havuzlar.Where(x => x.Yariyil == y)
                .OrderBy(x => x.Havuz.SecimKurallari.Select(k => k.Sira).DefaultIfEmpty(int.MaxValue).Min())
                .Select(x => new HavuzGorunumu(
                    x.Havuz.Kod, x.Havuz.Ad, havuzTurleri.GetValueOrDefault(x.Havuz.HavuzTuruId, ""),
                    x.Havuz.SecimKurallari.Sum(k => k.SecimSayisi),
                    x.Havuz.HavuzDersleri.Select(b => b.Ders)
                        .OrderBy(d => d.Sira ?? int.MaxValue).ThenBy(d => d.Kod, StringComparer.Ordinal)
                        .Select(d => Satir(d, diller)).ToList()))
                .ToList()))
            .ToList();

        return new MufredatViewModel
        {
            Ad = mufredat.Ad,
            Gecerli = mufredat.Gecerli,
            Yariyillar = model,
            DersSayisi = mufredat.Dersler.Count,
            IcerigiOlmayanDersSayisi = mufredat.Dersler.Count(d => d.IcerikDurumu is not (IcerikDurumu.Mevcut or IcerikDurumu.Eksik)),
        };
    }
}
