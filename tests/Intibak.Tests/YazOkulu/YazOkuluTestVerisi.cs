using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;

namespace Intibak.Tests.YazOkulu;

/// <summary>Bütün üniversite, ders, öğrenci ve puan değerleri sentetiktir; gerçek ÖSYM verisi değildir.</summary>
internal static class YazOkuluTestVerisi
{
    public static YazOkuluKuralAyarlari Ayar => YazOkuluKuralAyarlari.Varsayilan;

    public static YazOkuluDersKarti Kart(int id = 1, decimal kredi = 3m, decimal? akts = 5m) => new()
    {
        Id = id, Sira = id, DersId = 100 + id, DersKodu = $"SNT{id:000}", DersAdi = $"Sentetik Ders {id}",
        DersKredisi = 3m, DersAktsi = 5m, DersOgretimDiliId = 1, DersYariyili = 3, DersDurumu = YazOkuluDersDurumu.BasarisizDers,
        KarsiUniversite = "Sentetik Üniversitesi", KarsiProgram = "Sentetik Mühendislik", OgrenciBeyani = true,
        KarsiDersKodu = $"KRS{id}", KarsiDersAdi = $"Karşı Ders {id}", YerelKredi = kredi, KarsiAkts = akts, KarsiOgretimDiliId = 1,
        YazOkuluBaslangic = new(2027, 7, 1), YazOkuluBitis = new(2027, 8, 15),
    };

    /// <summary>Gönderime hazır taslak: açık 2027 dönemi, tamamlanmış genel bilgiler, transkript ve verilen kartlar.</summary>
    public static YazOkuluBasvurusu Taslak(params YazOkuluDersKarti[] kartlar) => new()
    {
        Id = 7, BasvuruNo = "Y-2027-00001", OgrenciKullaniciId = "ogrenci-1",
        Ogrenci = new Kullanici { Id = "ogrenci-1", UserName = "231201001", AdSoyad = "Sentetik Öğrenci" },
        Donem = new YazOkuluDonemi { Id = 1, Yil = 2027, Acik = true },
        GirisTuru = GirisTuru.Yks, OgretimTuru = OgretimTuru.Normal, YerlestigiYil = 2023, ProfilGirisYili = 2023, PuanSinavi = OsymSinavi.Yks,
        StajDurumu = StajDurumu.Yok, OncekiYazOkuluKredi = 0, OncekiYazOkuluAkts = 0,
        Kartlar = kartlar.ToList(),
        Belgeler =
        [
            new YazOkuluBelgesi { Id = 1, Tur = BelgeTuru.Transkript, OrijinalAd = "transkript.pdf", DepoAdi = "depo", Sha256 = new string('0', 64), Boyut = 1 },
        ],
    };

    public static YazOkuluBasvurusu Gonderilmis(params YazOkuluDersKarti[] kartlar)
    {
        var b = Taslak(kartlar);
        b.Durum = YazOkuluBasvuruDurumu.Gonderildi;
        return b;
    }

    public static GenelBilgiGirdisi Genel() => new(StajDurumu.Yok, null, null, false, 0, 0, null, null);

    public static KartGirdisi Girdi() => new(101, YazOkuluDersDurumu.BasarisizDers, HarfNotu.FF, null, "Sentetik Üniversitesi", "Sentetik Mühendislik",
        "KRS1", "Karşı Ders", 3m, 5m, 1, new(2027, 7, 1), new(2027, 8, 15), null, null, null);
}
