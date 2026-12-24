using Intibak.Web.Domain;

namespace Intibak.Web.Services.Ciktilar;

public sealed record DilekceDersi(string Kod, string Ad, decimal? Akts);

/// <summary>Dilekçe verisi yalnızca öğrencinin başvurusu ve profilinden üretilir.</summary>
public sealed record DilekceVerisi(
    string BasvuruNo, string AdSoyad, string OgrenciNo, string CepTelefonu,
    GirisTuru GirisTuru, short GirisYili, OgretimTuru OgretimTuru,
    string? GeldigiUniversite, string? GeldigiFakulteProgram, MuafiyetTalebiTuru? TalepTuru,
    string? Gerekce, IReadOnlyList<DilekceDersi> Dersler, DateOnly? GonderimTarihi)
{
    public bool Taslak => GonderimTarihi is null;

    public static DilekceVerisi Olustur(MuafiyetBasvurusu basvuru, Kullanici ogrenci,
        OgrenciProfili profil, IReadOnlyList<TranskriptDersi> transkript)
    {
        var dersler = transkript.ToDictionary(d => d.Id);
        var kontrolDersleri = transkript.OrderBy(d => d.Sira).Select(d => new KontrolDersi(d.Id, d.Kod,
            d.HarfNotu, d.YabanciDil, d.IcerikBelgeId, d.MuafiyetIsteniyor, d.Akts, d.HaftalikSaat));
        var talepEdilen = GonderimKontrolu.TalepEdilenDersler(basvuru.TalepTuru, kontrolDersleri)
            .Select(d => new DilekceDersi(d.Kod, dersler[d.Id].Ad, d.Akts)).ToList();

        return new DilekceVerisi(basvuru.BasvuruNo, ogrenci.AdSoyad, ogrenci.UserName ?? "", profil.CepTelefonu,
            basvuru.KayitSekli ?? profil.GirisTuru, profil.GirisYili, basvuru.OgretimTuru ?? profil.OgretimTuru,
            basvuru.GeldigiUniversite, basvuru.GeldigiFakulteProgram, basvuru.TalepTuru,
            basvuru.TalepTuru == MuafiyetTalebiTuru.SecilenDersler ? basvuru.TalepGerekcesi : null,
            talepEdilen, basvuru.GonderilmeZamani is { } an ? TurkiyeZamani.Gun(an) : null);
    }
}
