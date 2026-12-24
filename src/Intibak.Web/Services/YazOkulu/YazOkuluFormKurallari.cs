using System.Globalization;
using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>1. adımda öğrencinin girdiği alanlar. GANO ve taban puan burada yoktur: öğrenci giremez (Md. 17, Karar Y-15).</summary>
public sealed record GenelBilgiGirdisi(StajDurumu? StajDurumu, DateOnly? StajBaslangic, DateOnly? StajBitis, bool MezuniyetBeyani,
    decimal? OncekiYazOkuluKredi, decimal? OncekiYazOkuluAkts, decimal? SuYazOkuluKredi, decimal? SuYazOkuluAkts);

/// <summary>
/// 2. adımda bir ders kartının girdisi. <paramref name="OsymProgramPuaniId"/> doluysa üniversite ve program ÖSYM
/// listesinden alınır, metin alanları yok sayılır; boşsa elle girilen adlar "öğrenci beyanı" olur.
/// </summary>
public sealed record KartGirdisi(int DersId, YazOkuluDersDurumu DersDurumu, HarfNotu? MevcutNot,
    int? OsymProgramPuaniId, string? KarsiUniversite, string? KarsiProgram,
    string? KarsiDersKodu, string? KarsiDersAdi, decimal? YerelKredi, decimal? KarsiAkts, int? KarsiOgretimDiliId,
    DateOnly? YazOkuluBaslangic, DateOnly? YazOkuluBitis, string? TakvimBaglantisi, string? IcerikBaglantisi, int? IcerikBelgeId);

/// <summary>Öğrenci başvurusunun deterministik biçim ve adım kuralları (Yönerge Md. 17); veritabanına bağlı değildir.</summary>
public static class YazOkuluFormKurallari
{
    public const int DersKoduEnUzun = 20;
    public const int DersAdiEnUzun = 200;
    public const int BaglantiEnUzun = 500;
    public const int GanoOndalikBasamak = 4;

    /// <summary>Yaz okulu başvuru numarası: Y-YYYY-NNNNN (Karar Y-9, geçici).</summary>
    public static string BasvuruNo(int yil, int sira)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(yil, 1000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(yil, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(sira, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sira, 99_999);
        return string.Create(CultureInfo.InvariantCulture, $"Y-{yil}-{sira:D5}");
    }

    /// <summary>
    /// Y17.3: numaranın ilk iki hanesinden yerleşme yılı (23… → 2023). Gelecekte kalan değer önceki yüzyıla aittir;
    /// geçerli bir giriş yılı çıkmıyorsa null.
    /// </summary>
    public static short? YerlestigiYil(string? ogrenciNo, int buYil)
    {
        if (ogrenciNo is not { Length: >= 2 } || !char.IsAsciiDigit(ogrenciNo[0]) || !char.IsAsciiDigit(ogrenciNo[1])) return null;
        var yil = 2000 + (ogrenciNo[0] - '0') * 10 + (ogrenciNo[1] - '0');
        if (yil > buYil) yil -= 100;
        return OgrenciProfiliKurallari.GirisYiliGecerliMi(yil, buYil) ? (short)yil : null;
    }

    /// <summary>Y17.13: modüldeki tek sert engel. Sınır dolunca yeni kart eklenemez.</summary>
    public static bool KartEklenebilirMi(int kartSayisi, bool mezuniyetBeyani, YazOkuluKuralAyarlari ayar) =>
        kartSayisi < ayar.DonemSiniri(mezuniyetBeyani).Ders;

    public static IReadOnlyList<string> GenelBilgiHatalari(GenelBilgiGirdisi g)
    {
        var hatalar = new List<string>();
        if (g.StajDurumu is null || !Enum.IsDefined(g.StajDurumu.Value)) hatalar.Add("Staj durumunu seçin.");
        if (g.StajDurumu == Domain.StajDurumu.Var && g.StajBaslangic is { } bas && g.StajBitis is { } bit && bit < bas)
            hatalar.Add("Staj bitişi başlangıcından önce olamaz.");
        KrediAkts(g.OncekiYazOkuluKredi, "Önceki yaz okulu kredisi", zorunlu: true, hatalar);
        KrediAkts(g.OncekiYazOkuluAkts, "Önceki yaz okulu AKTS'si", zorunlu: true, hatalar);
        KrediAkts(g.SuYazOkuluKredi, "Selçuk Üniversitesinden bu yaz alınan kredi", zorunlu: false, hatalar);
        KrediAkts(g.SuYazOkuluAkts, "Selçuk Üniversitesinden bu yaz alınan AKTS", zorunlu: false, hatalar);
        return hatalar;
    }

    public static IReadOnlyList<string> KartHatalari(KartGirdisi k)
    {
        var hatalar = new List<string>();
        if (!Enum.IsDefined(k.DersDurumu)) hatalar.Add("Ders durumunu seçin.");
        if (k.MevcutNot is { } not && !Enum.IsDefined(not)) hatalar.Add("Mevcut notu listeden seçin.");
        else if (DurumNotHatasi(k.DersDurumu, k.MevcutNot) is { } hata) hatalar.Add(hata);

        if (k.OsymProgramPuaniId is null)
        {
            Metin(k.KarsiUniversite, "Karşı üniversite", OsymTabanPuanCsv.AdEnUzun, hatalar);
            Metin(k.KarsiProgram, "Karşı program", OsymTabanPuanCsv.AdEnUzun, hatalar);
        }
        Metin(k.KarsiDersKodu, "Karşı dersin kodu", DersKoduEnUzun, hatalar);
        Metin(k.KarsiDersAdi, "Karşı dersin adı", DersAdiEnUzun, hatalar);
        KrediAkts(k.YerelKredi, "Karşı dersin yerel kredisi", zorunlu: true, hatalar);
        KrediAkts(k.KarsiAkts, "Karşı dersin AKTS'si", zorunlu: false, hatalar);
        if (k.KarsiOgretimDiliId is null) hatalar.Add("Karşı dersin öğretim dilini seçin.");

        if (k.YazOkuluBaslangic is null || k.YazOkuluBitis is null) hatalar.Add("Yaz okulunun başlangıç ve bitiş tarihlerini girin.");
        else if (k.YazOkuluBitis < k.YazOkuluBaslangic) hatalar.Add("Yaz okulunun bitişi başlangıcından önce olamaz.");

        if (!BaglantiGecerliMi(k.TakvimBaglantisi)) hatalar.Add($"Takvim bağlantısı {BaglantiKurali}");
        if (!BaglantiGecerliMi(k.IcerikBaglantisi)) hatalar.Add($"İçerik bağlantısı {BaglantiKurali}");
        return hatalar;
    }

    private const string BaglantiKurali = "https:// veya http:// ile başlayan geçerli bir adres olmalıdır (en fazla 500 karakter).";

    /// <summary>
    /// Ders durumu ile mevcut notun tutarlılığı (Y17.8, Karar Y-6, geçici). R-Y Md. 9/3'e göre not yükseltme başarılı ders
    /// içindir: FF ve F "başarısız ders"tir. Tersi de geçerlidir; yoksa başarılı ders "başarısız" seçilerek BB kontrolü atlanırdı.
    /// </summary>
    public static string? DurumNotHatasi(YazOkuluDersDurumu durum, HarfNotu? not) => (durum, not) switch
    {
        (YazOkuluDersDurumu.DahaOnceAlinmamis, not null) => "Daha önce alınmamış ders için mevcut not girilmez.",
        (YazOkuluDersDurumu.NotYukseltme, HarfNotu.FF or HarfNotu.F) => "FF ve F notlu ders için ders durumunu “Başarısız ders” seçin.",
        (YazOkuluDersDurumu.BasarisizDers, HarfNotu.AA or HarfNotu.BA or HarfNotu.BB or HarfNotu.CB or HarfNotu.CC or HarfNotu.NotsuzBasarili) =>
            "Başarılı olunan ders “Başarısız ders” olarak seçilemez.",
        _ => null,
    };

    /// <summary>Boş bağlantı geçerlidir (isteğe bağlı). Yalnızca mutlak http/https adresi; kullanıcı bilgisi içeren adres reddedilir.</summary>
    public static bool BaglantiGecerliMi(string? baglanti) =>
        string.IsNullOrWhiteSpace(baglanti)
        || (baglanti.Trim().Length <= BaglantiEnUzun
            && Uri.TryCreate(baglanti.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && uri.Host.Length > 0 && uri.UserInfo.Length == 0);

    public const string DonemKapali = "Yaz okulu başvuru dönemi kapalı; taslağınız korunur ancak değiştirilemez ve gönderilemez.";
    public const string SonucYayinlandi = "Bu yaz döneminin sonuçları yayınlandı; taslağınız değiştirilemez ve gönderilemez.";

    /// <summary>
    /// Taslağı değiştirmenin (genel bilgiler, ders kartı, belge) ve göndermenin dönem koşulu; tek kural burasıdır: dönem açık
    /// ve sonuçları yayınlanmamış olmalı. Görüntüleme ve taslağı silme bu koşula bağlı değildir. Engel yoksa null.
    /// </summary>
    public static string? DonemEngeli(YazOkuluDonemi donem) =>
        donem.SonucYayinlanmaZamani is not null ? SonucYayinlandi : donem.Acik ? null : DonemKapali;

    /// <summary>1. adım tamam mı? Tamam değilken kart eklenemez (Y17.1).</summary>
    public static bool GenelBilgilerTamamMi(YazOkuluBasvurusu b) =>
        b.StajDurumu is not null && b.OncekiYazOkuluKredi is not null && b.OncekiYazOkuluAkts is not null;

    /// <summary>
    /// 3. adım: gönderimi engelleyen eksikler. Ön kontrol sonuçları burada yer almaz; uyuşmazlık gönderimi engellemez (Y17.12).
    /// </summary>
    public static IReadOnlyList<string> GonderimEksikleri(YazOkuluBasvurusu b, bool profilVar, bool donemAcik, YazOkuluKuralAyarlari ayar)
    {
        var eksikler = new List<string>();
        if (!donemAcik) eksikler.Add(DonemKapali);
        if (!profilVar) eksikler.Add("Profiliniz doldurulmamış.");
        if (!GenelBilgilerTamamMi(b)) eksikler.Add("1. adım: genel bilgiler tamamlanmamış.");
        if (b.YerlestigiYil is null) eksikler.Add("1. adım: yerleştiğiniz yıl öğrenci numaranızdan belirlenemedi; bölümünüze başvurun.");
        if (b.Belgeler.All(d => d.Tur != BelgeTuru.Transkript)) eksikler.Add("1. adım: güncel transkript yüklenmemiş.");
        foreach (var d in b.Belgeler.Where(d => d.KontrolDurumu == BelgeKontrolDurumu.Gecmedi))
            eksikler.Add($"“{d.OrijinalAd}” belgesi kontrolden geçmedi; belgeyi silip doğrusunu yükleyin.");

        var sinir = ayar.DonemSiniri(b.MezuniyetBeyani).Ders;
        if (b.Kartlar.Count == 0) eksikler.Add("2. adım: almak istediğiniz ders eklenmemiş.");
        // Karar Y-11 (geçici): mezuniyet beyanı kaldırılınca fazla kart silinmez, gönderim engellenir.
        else if (b.Kartlar.Count > sinir) eksikler.Add($"2. adım: en fazla {sinir} ders seçebilirsiniz; {b.Kartlar.Count - sinir} dersi çıkarın.");
        return eksikler;
    }

    private static void KrediAkts(decimal? deger, string ad, bool zorunlu, List<string> hatalar)
    {
        if (deger is not { } d)
        {
            if (zorunlu) hatalar.Add($"{ad} girilmelidir (yoksa 0).");
        }
        else if (d < 0 || d > HucreAyristirici.KrediAktsEnCok || decimal.Round(d, 2) != d)
        {
            hatalar.Add($"{ad} 0 ile 999,99 arasında ve en fazla 2 ondalık basamaklı olmalıdır.");
        }
    }

    private static void Metin(string? deger, string ad, int enUzun, List<string> hatalar)
    {
        if (string.IsNullOrWhiteSpace(deger)) hatalar.Add($"{ad} girilmelidir.");
        else if (deger.Trim().Length > enUzun) hatalar.Add($"{ad} en fazla {enUzun} karakter olabilir.");
        else if (deger.Any(char.IsControl)) hatalar.Add($"{ad} geçersiz karakter içeriyor.");
    }
}
