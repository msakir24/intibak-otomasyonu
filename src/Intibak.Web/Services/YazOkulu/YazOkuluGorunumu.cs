using System.Globalization;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>Yaz okulu kayıtlarının sayfa modellerine dönüşümü; öğrenci ve komisyon ekranlarında ortaktır. Veritabanına bağlı değildir.</summary>
public static class YazOkuluGorunumu
{
    private const string Belirtilmemis = "Belirtilmemiş";

    /// <param name="gorusGoster">Öğrenci ekranında yalnızca <see cref="YazOkuluGorusKurallari.OgrenciyeGorunurMu"/> doğruysa verilir.</param>
    /// <param name="gerekceOner">Komisyon ekranında "Uygun değil" için gerekçe önerisi eklenir.</param>
    public static IReadOnlyList<YazKartGorunumu> Kartlar(YazOkuluBasvurusu b, BasvuruKontrolleri? kontroller, IReadOnlyDictionary<int, string> diller,
        bool gorusGoster, bool gerekceOner = false)
    {
        var belgeler = b.Belgeler.ToDictionary(d => d.Id, d => d.OrijinalAd);
        return b.Kartlar.OrderBy(k => k.Sira).Select(k => new YazKartGorunumu
        {
            Id = k.Id,
            BasvuruId = b.Id,
            DersKodu = k.DersKodu,
            DersAdi = k.DersAdi,
            DersKredisi = Sayi(k.DersKredisi),
            DersAktsi = Sayi(k.DersAktsi),
            DersDili = Dil(k.DersOgretimDiliId),
            DersYariyili = k.DersYariyili,
            DersDurumu = YazOkuluMetinleri.DersDurumuAdi(k.DersDurumu),
            MevcutNot = k.MevcutNot is { } not ? DersKurallari.Ad(not) : null,
            KarsiUniversite = k.KarsiUniversite,
            KarsiProgram = k.KarsiProgram,
            OgrenciBeyani = k.OgrenciBeyani,
            TabanPuan = k.KarsiTabanPuani is { } puan ? $"{Puan(puan)} ({k.KarsiPuanKaynakYili} tablosu)" : null,
            KarsiDersKodu = k.KarsiDersKodu,
            KarsiDersAdi = k.KarsiDersAdi,
            YerelKredi = Sayi(k.YerelKredi),
            KarsiAkts = k.KarsiAkts is { } akts ? Sayi(akts) : null,
            KarsiDil = Dil(k.KarsiOgretimDiliId),
            Tarihler = $"{YazOkuluMetinleri.Tarih(k.YazOkuluBaslangic)} – {YazOkuluMetinleri.Tarih(k.YazOkuluBitis)}",
            TakvimBaglantisi = Baglanti(k.TakvimBaglantisi),
            IcerikBaglantisi = Baglanti(k.IcerikBaglantisi),
            IcerikBelgeId = k.IcerikBelgeId,
            IcerikBelgeAdi = k.IcerikBelgeId is { } belgeId ? belgeler.GetValueOrDefault(belgeId) : null,
            Kontroller = KartKontrolleri(kontroller, k.Id) is { } kart ? Kontroller(kart) : YazKontrolGorunumu.Bos,
            Gorus = gorusGoster ? k.Gorus : null,
            Gerekce = gorusGoster ? k.Gerekce : null,
            IcerikDegerlendirildi = gorusGoster && k.IcerikEsdegerligiDegerlendirildi,
            GerekceOnerisi = gerekceOner && KartKontrolleri(kontroller, k.Id) is not null ? YazOkuluGorusKurallari.GerekceOnerisi(kontroller!, k.Id) : null,
        }).ToList();

        string Dil(int id) => diller.GetValueOrDefault(id, Belirtilmemis);
    }

    public static YazKontrolGorunumu Kontroller(IEnumerable<OnKontrol> kontroller)
    {
        var ozet = YazOkuluOnKontrolleri.Ozetle(kontroller);
        return new YazKontrolGorunumu(
            ozet.Sorunlar.Select(k => new YazKontrolSatiri(k.Ad,
                YazOkuluMetinleri.SonucAdi(k.Sonuc) + (k.EsasBolumceDogrulanmali ? " · esas bölümce doğrulanmalı" : ""),
                k.Aciklama, k.Sonuc == KontrolSonucu.Uyusmazlik)).ToList(),
            ozet.UygunOzeti, ozet.Notlar);
    }

    public static YazKontrolGorunumu GenelKontroller(BasvuruKontrolleri? kontroller) =>
        kontroller is null ? YazKontrolGorunumu.Bos : Kontroller(kontroller.Genel);

    public static IReadOnlyList<YazBelgeSatiri> Belgeler(YazOkuluBasvurusu b) =>
        b.Belgeler.OrderBy(d => d.Tur).ThenBy(d => d.YuklenmeZamani).ThenBy(d => d.Id)
            .Select(d => new YazBelgeSatiri(d.Id, d.Tur, BelgeKurallari.Ad(d.Tur), d.OrijinalAd, d.Boyut, d.YuklenmeZamani, BelgeKurallari.KontrolMetni(d.KontrolDurumu, d.KontrolNotu)))
            .ToList();

    /// <summary>Başvurunun genel bilgileri. GANO yalnızca kaynağından gelmişse gösterilir; taban puanın yokluğu açıkça yazılır.</summary>
    public static IReadOnlyList<(string Ad, string Deger)> GenelBilgiler(YazOkuluBasvurusu b)
    {
        List<(string, string)> satirlar =
        [
            ("Giriş türü", GirisTuru(b)),
            ("Öğretim türü", OgretimTuru(b)),
            ("Yerleştiği yıl", YerlestigiYil(b)),
            ("Programın taban puanı", TabanPuan(b) ?? "Veri yok"),
        ];
        if (b.Gano is { } gano)
            satirlar.Add(("GANO", $"{gano.ToString("0.00##", YazOkuluMetinleri.Tr)}{(b.GanoKaynagi is null ? "" : $" ({b.GanoKaynagi})")}"));
        satirlar.Add(("Staj", Staj(b)));
        satirlar.Add(("Mezuniyet beyanı", b.MezuniyetBeyani ? "Var" : "Yok"));
        satirlar.Add(("Önceki yaz okulları", Yuk(b.OncekiYazOkuluKredi, b.OncekiYazOkuluAkts)));
        satirlar.Add(("Bu yaz Selçuk Üniversitesinden", Yuk(b.SuYazOkuluKredi, b.SuYazOkuluAkts)));
        return satirlar;
    }

    public static string GirisTuru(YazOkuluBasvurusu b) => b.GirisTuru is { } tur ? OgrenciProfiliKurallari.Ad(tur) : "Profilde girilmemiş";

    public static string OgretimTuru(YazOkuluBasvurusu b) => b.OgretimTuru is { } tur ? OgrenciProfiliKurallari.Ad(tur) : "Profilde girilmemiş";

    public static string YerlestigiYil(YazOkuluBasvurusu b) =>
        b.YerlestigiYil?.ToString(CultureInfo.InvariantCulture) ?? "Öğrenci numarasından belirlenemedi";

    public static string? TabanPuan(YazOkuluBasvurusu b) => b.KendiTabanPuani is { } puan ? $"{Puan(puan)} ({b.YerlestigiYil} tablosu)" : null;

    /// <summary>Komisyon ekranındaki durum adı ve işaretinin sınıfı.</summary>
    public static (string Ad, string Sinif) PanelDurumu(YazOkuluBasvuruDurumu durum, int gorusSayisi) => durum switch
    {
        YazOkuluBasvuruDurumu.GorusTamamlandi => ("Görüşler tamamlandı", "pnl-durum-karar"),
        _ when gorusSayisi > 0 => ("İnceleniyor", "pnl-durum-inceleniyor"),
        _ => ("Yeni", "pnl-durum-yeni"),
    };

    public static YazProgramSecenegi Program(OsymProgramSecenegi p)
    {
        List<string> ayrinti = [p.ProgramKodu, OsymTabanPuanCsv.OgretimTurleri.First(o => o.Deger == p.OgretimTuru).Ad];
        if (p.BirimAdi is not null) ayrinti.Insert(0, p.BirimAdi);
        if (p.BursDurumu is { } burs) ayrinti.Add(OsymTabanPuanCsv.BursDurumlari.First(o => o.Deger == burs).Ad);
        ayrinti.Add($"{p.Yil} tablosu");
        return new YazProgramSecenegi(p.Id, p.UniversiteAdi, p.ProgramAdi, string.Join(" · ", ayrinti));
    }

    public static string SinavAdi(OsymSinavi sinav) => sinav == OsymSinavi.Yks ? "YKS" : "DGS";

    public static string Sayi(decimal deger) => deger.ToString("0.##", YazOkuluMetinleri.Tr);

    private static string Puan(decimal deger) => deger.ToString("0.00###", YazOkuluMetinleri.Tr);

    private static string Staj(YazOkuluBasvurusu b) => b.StajDurumu switch
    {
        StajDurumu.Yok => "Yok",
        StajDurumu.Var when b.StajBaslangic is { } bas && b.StajBitis is { } bit => $"Var ({YazOkuluMetinleri.Tarih(bas)} – {YazOkuluMetinleri.Tarih(bit)})",
        StajDurumu.Var => "Var (tarihler eksik)",
        _ => Belirtilmemis,
    };

    private static string Yuk(decimal? kredi, decimal? akts) =>
        kredi is null && akts is null ? Belirtilmemis
        : $"{(kredi is { } k ? Sayi(k) : "—")} kredi, {(akts is { } a ? Sayi(a) : "—")} AKTS";

    private static string? Baglanti(string? adres) =>
        !string.IsNullOrWhiteSpace(adres) && YazOkuluFormKurallari.BaglantiGecerliMi(adres) ? adres : null;

    // Kontroller kaydın ayrı bir okumasından gelir; arada değişen kart hata vermez, kontrolsüz gösterilir.
    private static IReadOnlyList<OnKontrol>? KartKontrolleri(BasvuruKontrolleri? kontroller, int kartId) =>
        kontroller?.Kartlar.SingleOrDefault(k => k.KartId == kartId)?.Kontroller;
}
