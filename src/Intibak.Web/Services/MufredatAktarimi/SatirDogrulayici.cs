using Intibak.Web.Domain;
using S = Intibak.Web.Services.MufredatAktarimi.MufredatSablonu;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Yapı doğrulamasından geçmiş dosyanın hücrelerini ve sayfalar arası ilişkileri doğrular (Aşama B2.4, proje notları §10).
/// Hücreler <see cref="HucreAyristirici"/> ile ayrıştırılır; doğrulama ilk hatada durmaz. Tek bir hata varsa sonuç null
/// döner ve hiçbir şey kaydedilmez. Bir satırın başka alanları hatalı olsa da kodu okunabiliyorsa bağlantılar bu koda göre
/// denetlenir; böylece tek bir hata, başka sayfalarda zincirleme "bulunamadı" hataları üretmez.
/// </summary>
public static class SatirDogrulayici
{
    // Uzunluklar veritabanı sütunlarıyla aynıdır (Data/Configurations).
    public const int MufredatAdiEnUzun = 200;
    public const int DersKoduEnUzun = 16;
    public const int DersAdiEnUzun = 200;
    public const int HavuzKoduEnUzun = 20;
    public const int HavuzAdiEnUzun = 150;

    /// <summary>Excel hücresinin alabildiği en uzun metin; veritabanında <c>nvarchar(max)</c>.</summary>
    public const int DersIcerigiEnUzun = 32_767;

    public static AktarilacakMufredat? Dogrula(AktarimYapisi yapi, MufredatReferanslari referanslar, AktarimBildirimleri bildirimler)
    {
        ArgumentNullException.ThrowIfNull(yapi);
        ArgumentNullException.ThrowIfNull(referanslar);
        ArgumentNullException.ThrowIfNull(bildirimler);
        var oncekiHataSayisi = bildirimler.Hatalar.Count();

        var dersler = DersleriOku(yapi.Dersler, referanslar, bildirimler);
        var dersDizini = KodDizini(yapi.Dersler, S.DersKodu, dersler, d => d.Kod, d => d.ExcelSatirNo, bildirimler);

        var havuzlar = HavuzlariOku(yapi.SecmeliHavuzlar, referanslar, bildirimler);
        var havuzDizini = KodDizini(yapi.SecmeliHavuzlar, S.HavuzKodu, havuzlar, h => h.Kod, h => h.ExcelSatirNo, bildirimler);

        var kurallar = SecimKurallariniOku(yapi.SecimKurallari, havuzDizini, bildirimler);
        var baglantilar = HavuzDersleriniOku(yapi.HavuzDersleri, havuzDizini, dersDizini, bildirimler);

        var farklar = yapi.KaynakFarklari is { } farkSayfasi
            ? KaynakFarklariniOku(farkSayfasi, dersDizini, referanslar, bildirimler)
            : [];

        SecmeliDersleriDenetle(yapi.Dersler, dersler, baglantilar, bildirimler);
        BosHavuzlariBildir(yapi.SecmeliHavuzlar, havuzlar, kurallar, baglantilar, bildirimler);
        var (ad, yazOkuluYili) = MufredatAlanlariniOku(yapi, dersler, bildirimler);

        if (bildirimler.Hatalar.Count() > oncekiHataSayisi) return null;

        // Buraya yalnızca hatasız dosyada gelinir: zorunlu değerlerin hepsi okunmuştur.
        var siraVerilmemis = kurallar.All(k => k.Sira is null);
        return new AktarilacakMufredat(
            ad!,
            (short?)yazOkuluYili,
            dersler.Select(d => new AktarilacakDers(d.Kod!, d.Ad!, (byte?)d.Yariyil, d.Kredi!.Value, d.Akts!.Value,
                d.OgretimDiliId!.Value, d.Tur!.Value, d.YazOkulu, d.Sira, d.Icerik, (byte?)d.TeorikSaat, (byte?)d.UygulamaSaat)).ToList(),
            havuzlar.Select(h => new AktarilacakHavuz(h.Kod!, h.Ad!, h.HavuzTuruId!.Value)).ToList(),
            kurallar.Select(k => new AktarilacakSecimKurali(k.HavuzKodu!, (byte)k.Yariyil!.Value, (byte)k.SecimSayisi!.Value,
                k.YuvaKredisi, k.YuvaAkts, siraVerilmemis ? k.SatirSirasi : k.Sira!.Value)).ToList(),
            baglantilar.Select(b => new AktarilacakHavuzDersi(b.HavuzKodu!, b.DersKodu!)).ToList(),
            farklar.Select(f => new AktarilacakKaynakFarki(f.DersKodu!, f.Alan!.Value, f.EsasKaynak!, f.EsasDeger!,
                f.KarsiKaynak!, f.KarsiDeger!, f.Aciklama)).ToList());
    }

    // ---- Satırlar ----

    private sealed record DersSatiri(int ExcelSatirNo, string? Kod, string? Ad, int? Yariyil, decimal? Kredi, decimal? Akts,
        int? OgretimDiliId, DersTuru? Tur, YazOkuluDurumu? YazOkulu, bool YazOkuluGirildi, int? Sira, string? Icerik,
        int? TeorikSaat, int? UygulamaSaat);

    private sealed record FarkSatiri(string? DersKodu, KaynakFarkiAlani? Alan, string? EsasKaynak, string? EsasDeger,
        string? KarsiKaynak, string? KarsiDeger, string? Aciklama);

    private sealed record HavuzSatiri(int ExcelSatirNo, string? Kod, string? Ad, int? HavuzTuruId);

    private sealed record KuralSatiri(int ExcelSatirNo, int SatirSirasi, string? HavuzKodu, int? Yariyil, int? SecimSayisi,
        decimal? YuvaKredisi, decimal? YuvaAkts, int? Sira);

    private sealed record BaglantiSatiri(int ExcelSatirNo, string? HavuzKodu, string? DersKodu);

    private static List<DersSatiri> DersleriOku(TabloSayfasi sayfa, MufredatReferanslari referanslar, AktarimBildirimleri b)
    {
        SiraTamliginiDenetle(sayfa, b);
        var satirlar = new List<DersSatiri>();
        var siralar = new Dictionary<int, int>();

        foreach (var satir in sayfa.VeriSatirlari)
        {
            var kod = Metin(sayfa, satir, S.DersKodu, true, DersKoduEnUzun, b);
            var ad = Metin(sayfa, satir, S.DersAdi, true, DersAdiEnUzun, b);
            var yariyil = TamSayi(sayfa, satir, S.Yariyil, false, MufredatKurallari.EnAzYariyil, MufredatKurallari.EnFazlaYariyil, b);
            var kredi = KrediAkts(sayfa, satir, S.Kredi, true, b);
            var akts = KrediAkts(sayfa, satir, S.Akts, true, b);
            var dil = Liste(sayfa, satir, S.OgretimDili, true, referanslar.OgretimDilleri, b);
            var tur = Liste(sayfa, satir, S.DersTuru, true, ListeSecenekleri.DersTurleri, b);
            var yazOkulu = Liste(sayfa, satir, S.YazOkulu, false, ListeSecenekleri.YazOkuluDurumlari, b);
            var sira = TamSayi(sayfa, satir, S.Sira, false, 1, int.MaxValue, b);
            var icerik = Metin(sayfa, satir, S.DersIcerigi, false, DersIcerigiEnUzun, b);
            var teorik = TamSayi(sayfa, satir, S.TeorikSaat, false, 0, byte.MaxValue, b);
            var uygulama = TamSayi(sayfa, satir, S.UygulamaSaat, false, 0, byte.MaxValue, b);

            // Yarıyıl yalnızca seçmeli derste boş olabilir (CK_Dersler_Yariyil_SecmeliDisi).
            if (tur is not null and not DersTuru.Secmeli && sayfa.Hucre(satir, S.Yariyil).BosMu)
            {
                b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.Yariyil, "Zorunlu ve ortak zorunlu derslerde yarıyıl boş bırakılamaz.");
            }

            if (sira is { } s && !siralar.TryAdd(s, satir.ExcelSatirNo))
            {
                b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.Sira, $"{s} sırası başka bir derste de kullanılmış (satır {siralar[s]}).");
            }

            satirlar.Add(new DersSatiri(satir.ExcelSatirNo, kod, ad, yariyil, kredi, akts, dil, tur, yazOkulu,
                !sayfa.Hucre(satir, S.YazOkulu).BosMu, sira, icerik, teorik, uygulama));
        }
        return satirlar;
    }

    private static List<HavuzSatiri> HavuzlariOku(TabloSayfasi sayfa, MufredatReferanslari referanslar, AktarimBildirimleri b) =>
        sayfa.VeriSatirlari.Select(satir => new HavuzSatiri(
            satir.ExcelSatirNo,
            Metin(sayfa, satir, S.HavuzKodu, true, HavuzKoduEnUzun, b),
            Metin(sayfa, satir, S.HavuzAdi, true, HavuzAdiEnUzun, b),
            Liste(sayfa, satir, S.HavuzTuru, true, referanslar.HavuzTurleri, b))).ToList();

    private static List<KuralSatiri> SecimKurallariniOku(TabloSayfasi sayfa, Dictionary<string, List<HavuzSatiri>> havuzDizini,
        AktarimBildirimleri b)
    {
        SiraTamliginiDenetle(sayfa, b);
        var satirlar = new List<KuralSatiri>();
        // Sıra, aynı havuz ve aynı yarıyıla ait kurallar arasında benzersizdir: havuz kodu → (yarıyıl, sıra) → satır.
        var siralar = new Dictionary<string, Dictionary<(int, int), int>>(TurkceKarsilastirma.Karsilastirici);

        for (var i = 0; i < sayfa.VeriSatirlari.Count; i++)
        {
            var satir = sayfa.VeriSatirlari[i];
            var havuzKodu = Metin(sayfa, satir, S.HavuzKodu, true, HavuzKoduEnUzun, b);
            var yariyil = TamSayi(sayfa, satir, S.Yariyil, true, MufredatKurallari.EnAzYariyil, MufredatKurallari.EnFazlaYariyil, b);
            var secimSayisi = TamSayi(sayfa, satir, S.SecimSayisi, true, 1, byte.MaxValue, b);
            var yuvaKredisi = KrediAkts(sayfa, satir, S.YuvaKredisi, false, b);
            var yuvaAkts = KrediAkts(sayfa, satir, S.YuvaAkts, false, b);
            var sira = TamSayi(sayfa, satir, S.Sira, false, 1, int.MaxValue, b);

            KodaBagla(havuzDizini, havuzKodu, sayfa.Konum(satir, S.HavuzKodu), S.SecmeliHavuzlar.Ad, "havuz kodu", b);

            if (havuzKodu is not null && yariyil is { } y && sira is { } s)
            {
                if (!siralar.TryGetValue(havuzKodu, out var havuzSiralari))
                {
                    siralar.Add(havuzKodu, havuzSiralari = []);
                }
                if (!havuzSiralari.TryAdd((y, s), satir.ExcelSatirNo))
                {
                    b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.Sira,
                        $"{s} sırası aynı havuzun {y}. yarıyıl kurallarında başka bir satırda da kullanılmış (satır {havuzSiralari[(y, s)]}).");
                }
            }

            // Satır sırası: boş olmayan veri satırlarının 1'den başlayan sırası (Excel satır numarası değil).
            satirlar.Add(new KuralSatiri(satir.ExcelSatirNo, i + 1, havuzKodu, yariyil, secimSayisi, yuvaKredisi, yuvaAkts, sira));
        }
        return satirlar;
    }

    private static List<BaglantiSatiri> HavuzDersleriniOku(TabloSayfasi sayfa, Dictionary<string, List<HavuzSatiri>> havuzDizini,
        Dictionary<string, List<DersSatiri>> dersDizini, AktarimBildirimleri b)
    {
        var satirlar = new List<BaglantiSatiri>();
        var ciftler = new Dictionary<string, Dictionary<string, int>>(TurkceKarsilastirma.Karsilastirici);

        foreach (var satir in sayfa.VeriSatirlari)
        {
            var havuzKodu = Metin(sayfa, satir, S.HavuzKodu, true, HavuzKoduEnUzun, b);
            var dersKodu = Metin(sayfa, satir, S.DersKodu, true, DersKoduEnUzun, b);

            KodaBagla(havuzDizini, havuzKodu, sayfa.Konum(satir, S.HavuzKodu), S.SecmeliHavuzlar.Ad, "havuz kodu", b);
            var ders = KodaBagla(dersDizini, dersKodu, sayfa.Konum(satir, S.DersKodu), S.Dersler.Ad, "ders kodu", b);

            if (ders?.Tur is { } tur && tur != DersTuru.Secmeli)
            {
                b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.DersKodu,
                    $"'{dersKodu}' seçmeli bir ders değil; zorunlu ve ortak zorunlu dersler havuza bağlanamaz.");
            }

            if (havuzKodu is not null && dersKodu is not null)
            {
                if (!ciftler.TryGetValue(havuzKodu, out var havuzDersleri))
                {
                    ciftler.Add(havuzKodu, havuzDersleri = new Dictionary<string, int>(TurkceKarsilastirma.Karsilastirici));
                }
                if (!havuzDersleri.TryAdd(dersKodu, satir.ExcelSatirNo))
                {
                    b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.DersKodu,
                        $"'{dersKodu}' dersi '{havuzKodu}' havuzuna birden fazla kez bağlanmış (ilki satır {havuzDersleri[dersKodu]}).");
                }
            }

            satirlar.Add(new BaglantiSatiri(satir.ExcelSatirNo, havuzKodu, dersKodu));
        }
        return satirlar;
    }

    /// <summary>
    /// "Kaynak Farkları" sayfası. Fark, dosyadaki bir derse ait olmalı; esas ve karşı değer gerçekten farklı olmalı; esas değer
    /// dersin dosyadaki değeriyle aynı olmalı (ders kaydında esas kaynağın değeri tutulur). Aynı ders, alan ve karşı kaynak
    /// için tek fark olur.
    /// </summary>
    private static List<FarkSatiri> KaynakFarklariniOku(TabloSayfasi sayfa, Dictionary<string, List<DersSatiri>> dersDizini,
        MufredatReferanslari referanslar, AktarimBildirimleri b)
    {
        var satirlar = new List<FarkSatiri>();
        var anahtarlar = new Dictionary<string, int>(TurkceKarsilastirma.Karsilastirici);

        foreach (var satir in sayfa.VeriSatirlari)
        {
            var kod = Metin(sayfa, satir, S.DersKodu, true, DersKoduEnUzun, b);
            var alan = Liste(sayfa, satir, S.FarkAlani, true, ListeSecenekleri.KaynakFarkiAlanlari, b);
            var esasKaynak = Metin(sayfa, satir, S.EsasKaynak, true, MufredatKurallari.FarkKaynakEnUzun, b);
            var esasDeger = Metin(sayfa, satir, S.EsasDeger, true, MufredatKurallari.FarkDegerEnUzun, b);
            var karsiKaynak = Metin(sayfa, satir, S.KarsiKaynak, true, MufredatKurallari.FarkKaynakEnUzun, b);
            var karsiDeger = Metin(sayfa, satir, S.KarsiDeger, true, MufredatKurallari.FarkDegerEnUzun, b);
            var aciklama = Metin(sayfa, satir, S.FarkAciklamasi, false, MufredatKurallari.FarkAciklamaEnUzun, b);

            var ders = KodaBagla(dersDizini, kod, sayfa.Konum(satir, S.DersKodu), S.Dersler.Ad, "ders kodu", b);

            if (esasDeger is not null && karsiDeger is not null && MufredatKurallari.KaynakFarkiHatasi(esasDeger, karsiDeger) is { } ayni)
            {
                b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.KarsiDeger, ayni);
            }

            if (ders is not null && alan is { } a && esasDeger is not null
                && DersDegeri(ders, a, referanslar) is { } dosyadaki && !EsasDegerAyniMi(a, esasDeger, dosyadaki))
            {
                b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.EsasDeger,
                    $"Esas değer ('{esasDeger}') dersin '{S.Dersler.Ad}' sayfasındaki değeriyle ('{dosyadaki}') aynı değil.");
            }

            if (kod is not null && alan is { } fa && karsiKaynak is not null)
            {
                // Ayrıcı, adlarda geçmeyen bir karakterdir; anahtar Türkçe kurallarla büyük/küçük harfe duyarsız karşılaştırılır.
                var anahtar = $"{kod}|{(byte)fa}|{karsiKaynak}";
                if (!anahtarlar.TryAdd(anahtar, satir.ExcelSatirNo))
                {
                    b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.FarkAlani,
                        $"Bu dersin bu alanı için '{karsiKaynak}' farkı zaten girilmiş (satır {anahtarlar[anahtar]}).");
                }
            }

            satirlar.Add(new FarkSatiri(kod, alan, esasKaynak, esasDeger, karsiKaynak, karsiDeger, aciklama));
        }
        return satirlar;
    }

    // Dersin dosyadaki değeri, fark sayfasındaki esas değerle karşılaştırılacak biçimde; değer okunamadıysa null.
    private static string? DersDegeri(DersSatiri d, KaynakFarkiAlani alan, MufredatReferanslari referanslar) => alan switch
    {
        KaynakFarkiAlani.Ad => d.Ad,
        KaynakFarkiAlani.Kredi => d.Kredi?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        KaynakFarkiAlani.Akts => d.Akts?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        KaynakFarkiAlani.Tur => d.Tur is { } t ? ListeSecenekleri.DersTurleri.First(s => s.Deger == t).Ad : null,
        KaynakFarkiAlani.Yariyil => d.Yariyil?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        KaynakFarkiAlani.TeorikSaat => d.TeorikSaat?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        KaynakFarkiAlani.UygulamaSaat => d.UygulamaSaat?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        KaynakFarkiAlani.OgretimDili => d.OgretimDiliId is { } id ? referanslar.OgretimDilleri.FirstOrDefault(o => o.Deger == id)?.Ad : null,
        _ => null,
    };

    // Sayısal alanlar sayı olarak (4 = 4,0 = 4.0), metin alanları Türkçe kurallarla büyük/küçük harfe duyarsız karşılaştırılır.
    private static bool EsasDegerAyniMi(KaynakFarkiAlani alan, string esas, string dosyadaki)
    {
        if (alan is KaynakFarkiAlani.Ad or KaynakFarkiAlani.Tur or KaynakFarkiAlani.OgretimDili)
        {
            return TurkceKarsilastirma.Esit(TurkceKarsilastirma.Kirp(esas), dosyadaki);
        }
        var metin = TurkceKarsilastirma.Kirp(esas).Replace(',', '.');
        return decimal.TryParse(metin, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var e)
            && decimal.TryParse(dosyadaki, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var f)
            && e == f;
    }

    // ---- Sayfalar arası kurallar ----

    // Bağlantı satırının havuz kodu geçerli olmasa da ders bağlanmış sayılır; havuz hatası zaten kendi satırında raporlanır.
    private static void SecmeliDersleriDenetle(TabloSayfasi sayfa, List<DersSatiri> dersler, List<BaglantiSatiri> baglantilar,
        AktarimBildirimleri b)
    {
        var bagliDersler = new HashSet<string>(baglantilar.Select(x => x.DersKodu).OfType<string>(), TurkceKarsilastirma.Karsilastirici);
        foreach (var ders in dersler.Where(d => d.Tur == DersTuru.Secmeli && d.Kod is not null && !bagliDersler.Contains(d.Kod)))
        {
            b.HataEkle(sayfa.Ad, ders.ExcelSatirNo, S.DersKodu,
                $"Seçmeli ders hiçbir havuza bağlanmamış; '{S.HavuzDersleri.Ad}' sayfasında en az bir havuza bağlayın.");
        }
    }

    private static void BosHavuzlariBildir(TabloSayfasi sayfa, List<HavuzSatiri> havuzlar, List<KuralSatiri> kurallar,
        List<BaglantiSatiri> baglantilar, AktarimBildirimleri b)
    {
        var dersliHavuzlar = new HashSet<string>(baglantilar.Select(x => x.HavuzKodu).OfType<string>(), TurkceKarsilastirma.Karsilastirici);
        var kuralliHavuzlar = new HashSet<string>(kurallar.Select(x => x.HavuzKodu).OfType<string>(), TurkceKarsilastirma.Karsilastirici);

        foreach (var havuz in havuzlar.Where(h => h.Kod is not null))
        {
            if (!dersliHavuzlar.Contains(havuz.Kod!))
            {
                b.UyariEkle(sayfa.Ad, havuz.ExcelSatirNo, S.HavuzKodu, "Havuza hiç ders bağlanmamış.");
            }
            if (!kuralliHavuzlar.Contains(havuz.Kod!))
            {
                b.UyariEkle(sayfa.Ad, havuz.ExcelSatirNo, S.HavuzKodu, "Havuz için hiç seçim kuralı tanımlanmamış.");
            }
        }
    }

    private static (string? Ad, int? YazOkuluYili) MufredatAlanlariniOku(AktarimYapisi yapi, List<DersSatiri> dersler,
        AktarimBildirimleri b)
    {
        var adAlani = yapi.MufredatAlanlari[S.MufredatAdiAlani];
        HucreAyristirici.Metin(adAlani.Deger, new HucreKonumu(S.MufredatSayfasi, adAlani.ExcelSatirNo, S.MufredatAdiAlani),
            b, true, MufredatAdiEnUzun, out var ad);

        yapi.MufredatAlanlari.TryGetValue(S.YazOkuluYiliAlani, out var yilAlani);
        int? yil = null;
        if (yilAlani is not null)
        {
            HucreAyristirici.TamSayi(yilAlani.Deger, new HucreKonumu(S.MufredatSayfasi, yilAlani.ExcelSatirNo, S.YazOkuluYiliAlani),
                b, false, 1, short.MaxValue, out yil);
        }

        // Geçersiz bir yaz okulu değeri de "girilmiş" sayılır; ayrıca yıl hatası üretilir ki kullanıcı ikisini birlikte düzeltsin.
        var yazOkuluGirildi = dersler.Any(d => d.YazOkuluGirildi);
        var yilBos = yilAlani is null || yilAlani.Deger.BosMu;
        if (yazOkuluGirildi && yilBos)
        {
            b.HataEkle(S.MufredatSayfasi, yilAlani?.ExcelSatirNo, S.YazOkuluYiliAlani,
                $"'{S.Dersler.Ad}' sayfasında yaz okulu durumu girildiği için yaz okulu yılı boş bırakılamaz.");
        }
        else if (!yazOkuluGirildi && yil is not null)
        {
            b.UyariEkle(S.MufredatSayfasi, yilAlani!.ExcelSatirNo, S.YazOkuluYiliAlani,
                "Yaz okulu yılı girilmiş ama hiçbir derste yaz okulu durumu yok; yıl kullanılmaz.");
        }
        return (ad, yil);
    }

    // ---- Yardımcılar ----

    /// <summary>
    /// Sıra ya bütün satırlarda dolu ya bütün satırlarda boş olmalıdır. Kısmen doluysa her boş satır ayrı raporlanır.
    /// Geçersiz bir değer de "dolu" sayılır; değer hatası ayrıştırmada raporlanır.
    /// </summary>
    private static void SiraTamliginiDenetle(TabloSayfasi sayfa, AktarimBildirimleri b)
    {
        var bosSatirlar = sayfa.VeriSatirlari.Where(s => sayfa.Hucre(s, S.Sira).BosMu).ToList();
        if (bosSatirlar.Count == 0 || bosSatirlar.Count == sayfa.VeriSatirlari.Count) return;

        foreach (var satir in bosSatirlar)
        {
            b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, S.Sira,
                "Sıra bu sayfada bazı satırlarda dolu; ya bütün satırlarda dolu ya bütün satırlarda boş olmalıdır.");
        }
    }

    /// <summary>
    /// Okunabilen kodları Türkçe kurallarla (büyük/küçük harfe duyarsız) dizinler. Aynı kod birden fazla satırda geçerse
    /// tekrar eden her satır hata olarak raporlanır; dizinde bütün satırlar kalır ki başvurular "belirsiz" olarak raporlansın.
    /// </summary>
    private static Dictionary<string, List<T>> KodDizini<T>(TabloSayfasi sayfa, string sutun, List<T> satirlar,
        Func<T, string?> kod, Func<T, int> excelSatirNo, AktarimBildirimleri b)
    {
        var dizin = new Dictionary<string, List<T>>(TurkceKarsilastirma.Karsilastirici);
        foreach (var satir in satirlar)
        {
            if (kod(satir) is not { } k) continue;
            if (dizin.TryGetValue(k, out var oncekiler))
            {
                b.HataEkle(sayfa.Ad, excelSatirNo(satir), sutun,
                    $"'{k}' kodu sayfada birden fazla kez geçiyor (ilki satır {excelSatirNo(oncekiler[0])}).");
                oncekiler.Add(satir);
            }
            else
            {
                dizin.Add(k, [satir]);
            }
        }
        return dizin;
    }

    /// <summary>Başka sayfadaki koda başvuru. Kod okunamadıysa hata zaten raporlanmıştır; burada yeniden raporlanmaz.</summary>
    private static T? KodaBagla<T>(Dictionary<string, List<T>> dizin, string? kod, HucreKonumu konum, string hedefSayfa,
        string tanim, AktarimBildirimleri b) where T : class
    {
        if (kod is null) return null;
        if (!dizin.TryGetValue(kod, out var bulunanlar))
        {
            b.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, $"'{kod}' {tanim} '{hedefSayfa}' sayfasında bulunamadı.");
            return null;
        }
        if (bulunanlar.Count > 1)
        {
            b.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                $"'{kod}' {tanim} '{hedefSayfa}' sayfasında birden fazla satırda geçiyor; hangisinin kastedildiği belirsiz.");
            return null;
        }
        return bulunanlar[0];
    }

    private static string? Metin(TabloSayfasi sayfa, AktarimSatiri satir, string sutun, bool zorunlu, int enCokUzunluk,
        AktarimBildirimleri b) =>
        HucreAyristirici.Metin(sayfa.Hucre(satir, sutun), sayfa.Konum(satir, sutun), b, zorunlu, enCokUzunluk, out var d) ? d : null;

    private static int? TamSayi(TabloSayfasi sayfa, AktarimSatiri satir, string sutun, bool zorunlu, int enAz, int enCok,
        AktarimBildirimleri b) =>
        HucreAyristirici.TamSayi(sayfa.Hucre(satir, sutun), sayfa.Konum(satir, sutun), b, zorunlu, enAz, enCok, out var d) ? d : null;

    private static decimal? KrediAkts(TabloSayfasi sayfa, AktarimSatiri satir, string sutun, bool zorunlu, AktarimBildirimleri b) =>
        HucreAyristirici.KrediAkts(sayfa.Hucre(satir, sutun), sayfa.Konum(satir, sutun), b, zorunlu, out var d) ? d : null;

    private static T? Liste<T>(TabloSayfasi sayfa, AktarimSatiri satir, string sutun, bool zorunlu,
        IReadOnlyList<ListeSecenegi<T>> secenekler, AktarimBildirimleri b) where T : struct =>
        HucreAyristirici.ListeDegeri(sayfa.Hucre(satir, sutun), sayfa.Konum(satir, sutun), b, zorunlu, secenekler, out var d) ? d : null;
}
