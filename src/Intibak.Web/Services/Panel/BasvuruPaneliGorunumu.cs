using System.Globalization;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services.Panel;

/// <summary>
/// Bölüm panelinin sayfa modelleri (B6.3); veritabanına bağlı değildir. Taslak başvuru hiçbir modele girmez (veri
/// kaynağı zaten taslağı getirmez; burada ikinci kez elenir). Durumlar iş akışını gösterir, Fakülte Yönetim Kurulu kararı
/// değildir (Md. 12); karar veya muafiyet sonucu gösterilmez.
/// </summary>
public static class BasvuruPaneliGorunumu
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Personelin görebildiği durumlar (taslak hariç), iş akışı sırasıyla.</summary>
    public static IReadOnlyList<BasvuruDurumu> ListelenenDurumlar { get; } =
    [
        BasvuruDurumu.Yeni,
        BasvuruDurumu.Inceleniyor,
        BasvuruDurumu.KararHazir,
        BasvuruDurumu.UstYaziHazir,
        BasvuruDurumu.DekanligaGonderildi,
    ];

    public static string DurumAdi(BasvuruDurumu durum) => durum switch
    {
        BasvuruDurumu.Yeni => "Yeni",
        BasvuruDurumu.Inceleniyor => "İnceleniyor",
        BasvuruDurumu.KararHazir => "Karar hazır",
        BasvuruDurumu.UstYaziHazir => "Üst yazı hazır",
        BasvuruDurumu.DekanligaGonderildi => "Dekanlığa gönderildi",
        _ => throw new ArgumentOutOfRangeException(nameof(durum), durum, "Taslak personele gösterilmez."),
    };

    /// <summary>Durum işaretinin rengi: yeni sarı, incelenen lacivert, karar sonrası koyu metin rengi.</summary>
    public static string DurumSinifi(BasvuruDurumu durum) => durum switch
    {
        BasvuruDurumu.Yeni => "pnl-durum-yeni",
        BasvuruDurumu.Inceleniyor => "pnl-durum-inceleniyor",
        _ => "pnl-durum-karar",
    };

    // ---- Dönemler ----

    public static DonemlerViewModel Donemler(IEnumerable<DonemSayimi> sayimlar, (short AkademikYil, DonemTuru Tur) guncel,
        IEnumerable<DonemSureKaydi>? sureKayitlari = null, BasvuruSureTakibi? sureTakibi = null)
    {
        var sureSayimlari = (sureKayitlari ?? [])
            .Select(k => (k.DonemId, Durum: sureTakibi?.Hesapla(k.Durum, k.YaziTarihi, k.GonderilmeZamani)?.Durum))
            .ToLookup(k => (k.DonemId, k.Durum));
        var donemler = sayimlar.Where(s => s.Durum != BasvuruDurumu.Taslak)
            .GroupBy(s => (s.DonemId, s.AkademikYil, s.Tur))
            .Select(g => (g.Key.AkademikYil, g.Key.Tur, Ozet: new DonemOzeti(
                g.Key.DonemId,
                BasvuruKurallari.DonemAdi(g.Key.AkademikYil, g.Key.Tur),
                g.Sum(s => s.Sayi),
                Say(g, BasvuruDurumu.Yeni),
                Say(g, BasvuruDurumu.Inceleniyor),
                Say(g, BasvuruDurumu.KararHazir),
                sureSayimlari[(g.Key.DonemId, BasvuruSureDurumu.Yaklasiyor)].Count(),
                sureSayimlari[(g.Key.DonemId, BasvuruSureDurumu.Gecikti)].Count())))
            .ToList();

        var simdiki = donemler.FirstOrDefault(d => d.AkademikYil == guncel.AkademikYil && d.Tur == guncel.Tur).Ozet
                      ?? new DonemOzeti(null, BasvuruKurallari.DonemAdi(guncel.AkademikYil, guncel.Tur), 0, 0, 0, 0);

        var arsiv = donemler.Where(d => d.Ozet != simdiki)
            .GroupBy(d => d.AkademikYil)
            .OrderByDescending(g => g.Key)
            .Select(g => new ArsivYili($"{g.Key}–{g.Key + 1}", g.OrderBy(d => d.Tur).Select(d => d.Ozet).ToList()))
            .ToList();

        return new DonemlerViewModel(simdiki, arsiv);
    }

    private static int Say(IEnumerable<DonemSayimi> sayimlar, BasvuruDurumu durum) =>
        sayimlar.Where(s => s.Durum == durum).Sum(s => s.Sayi);

    // ---- Liste ----

    /// <summary>
    /// Dönemin listesi: taslak elenir; arama ad soyad, öğrenci no ve başvuru noda Türkçe harf kurallarıyla (İ/i, I/ı)
    /// büyük/küçük harfe duyarsız yapılır; en eski gönderilen başvuru en üstte.
    /// </summary>
    public static BasvuruListesiViewModel Liste(Donem donem, IEnumerable<ListeKaydi> kayitlar, string? ara, BasvuruDurumu? durum,
        BasvuruSureTakibi? sureTakibi = null, BasvuruSureDurumu? sure = null)
    {
        var gonderilmis = kayitlar.Where(k => k.Durum != BasvuruDurumu.Taslak).ToList();
        var aranan = ara?.Trim();
        var durumSuzgeci = durum is { } d && ListelenenDurumlar.Contains(d) ? durum : null;
        var sureSuzgeci = sure is BasvuruSureDurumu.Yaklasiyor or BasvuruSureDurumu.Gecikti ? sure : null;

        var satirlar = gonderilmis
            .Where(k => durumSuzgeci is null || k.Durum == durumSuzgeci)
            .Where(k => string.IsNullOrEmpty(aranan) || Icerir(k.AdSoyad, aranan) || Icerir(k.OgrenciNo, aranan) || Icerir(k.BasvuruNo, aranan) || Icerir(k.YaziSayisi ?? "", aranan))
            .OrderBy(k => k.GonderilmeZamani ?? DateTime.MaxValue)
            .ThenBy(k => k.BasvuruNo, StringComparer.Ordinal)
            .Select(k => new ListeSatiri(k.Id, k.BasvuruNo, k.OgrenciNo, k.AdSoyad, k.GeldigiUniversite ?? "—",
                k.GonderilmeZamani, DurumAdi(k.Durum), DurumSinifi(k.Durum), k.YaziSayisi, k.YaziTarihi,
                sureTakibi?.Hesapla(k.Durum, k.YaziTarihi, k.GonderilmeZamani)))
            .Where(k => sureSuzgeci is null || k.Sure?.Durum == sureSuzgeci)
            .ToList();

        return new BasvuruListesiViewModel(donem.Id, BasvuruKurallari.DonemAdi(donem.AkademikYil, donem.Tur), gonderilmis.Count,
            satirlar, string.IsNullOrEmpty(aranan) ? null : aranan, durumSuzgeci,
            ListelenenDurumlar.Select(x => new DurumSecenegi(x, DurumAdi(x))).ToList(), sureSuzgeci);
    }

    public static bool Icerir(string? metin, string aranan) =>
        metin is not null && Tr.CompareInfo.IndexOf(metin, aranan, CompareOptions.IgnoreCase) >= 0;

    // ---- Ayrıntı ----

    public static BasvuruAyrintisiViewModel Ayrinti(MuafiyetBasvurusu b, OgrenciProfili? profil,
        BasvuruSureTakibi? sureTakibi = null)
    {
        if (b.Durum == BasvuruDurumu.Taslak) throw new InvalidOperationException("Taslak başvuru personele gösterilmez.");

        var dersler = b.TranskriptDersleri.OrderBy(d => d.Sira).ToList();
        var talepEdilen = GonderimKontrolu.TalepEdilenDersler(b.TalepTuru,
                dersler.Select(d => new KontrolDersi(d.Id, d.Kod, d.HarfNotu, d.YabanciDil, d.IcerikBelgeId, d.MuafiyetIsteniyor, d.Akts, d.HaftalikSaat)))
            .Select(d => d.Id).ToHashSet();
        var belgeAdlari = b.Belgeler.ToDictionary(x => x.Id, x => x.OrijinalAd);

        return new BasvuruAyrintisiViewModel(
            b.Id,
            b.BasvuruNo,
            b.DonemId,
            b.Donem is { } donem ? BasvuruKurallari.DonemAdi(donem.AkademikYil, donem.Tur) : "Dönemi belirlenmemiş",
            b.Ogrenci.AdSoyad,
            b.Ogrenci.UserName ?? string.Empty,
            b.GonderilmeZamani,
            DurumAdi(b.Durum),
            DurumSinifi(b.Durum),
            profil is null ? null : OgrenciProfiliKurallari.Ad(profil.GirisTuru),
            profil?.GirisYili,
            b.GeldigiUniversite,
            b.GeldigiFakulteProgram,
            b.KayitSekli is { } kayit ? OgrenciProfiliKurallari.Ad(kayit) : null,
            b.OgretimTuru is { } ogretim ? OgrenciProfiliKurallari.Ad(ogretim) : null,
            b.TalepTuru switch
            {
                MuafiyetTalebiTuru.TumUygunDersler => "Uygun olan tüm derslerden muafiyet istendi.",
                MuafiyetTalebiTuru.SecilenDersler => "Yalnızca seçilen derslerden muafiyet istendi.",
                _ => "Muafiyet talebi seçilmemiş.",
            },
            string.IsNullOrWhiteSpace(b.TalepGerekcesi) ? null : b.TalepGerekcesi,
            dersler.Select(d => new AyrintiDersi(
                d.Kod,
                d.Ad,
                Sayi(d.Kredi),
                d.Akts is { } akts ? Sayi(akts) : "—",
                d.HaftalikSaat is { } saat ? saat.ToString(Tr) : "—",
                NotAdi(d.HarfNotu),
                d.YabanciDil,
                talepEdilen.Contains(d.Id),
                talepEdilen.Contains(d.Id) ? "Talep edildi"
                    : DersKurallari.BasarisizMi(d.HarfNotu) ? "Başarısız; talep dışı"
                    : "Talep edilmedi",
                d.IcerikBelgeId,
                d.IcerikBelgeId is { } id && belgeAdlari.TryGetValue(id, out var ad) ? ad : null)).ToList(),
            talepEdilen.Count,
            b.Belgeler.OrderBy(x => x.Tur).ThenBy(x => x.YuklenmeZamani)
                .Select(x => new AyrintiBelgesi(x.Id, BelgeKurallari.Ad(x.Tur), x.OrijinalAd, BelgeKurallari.KontrolMetni(x.KontrolDurumu, x.KontrolNotu)))
                .ToList(),
            sureTakibi?.Hesapla(b.Durum, b.GelenYazi?.Tarih, b.GonderilmeZamani));
    }

    public static string NotAdi(HarfNotu not) => not == HarfNotu.NotsuzBasarili ? "Notsuz başarılı" : not.ToString();

    private static string Sayi(decimal d) => d.ToString("0.##", Tr);
}
