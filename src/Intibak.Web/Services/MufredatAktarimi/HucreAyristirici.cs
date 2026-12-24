using System.Globalization;
using System.Text.RegularExpressions;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>Bildirimlerde gösterilecek hücre konumu: sayfa adı, Excel satır numarası ve sütun başlığı.</summary>
public readonly record struct HucreKonumu(string Sayfa, int Satir, string Sutun);

/// <summary>
/// Tek bir hücreyi türüne göre (boş, metin, sayı, Excel hatası) ayrıştırır ve proje notları §10 kurallarıyla doğrular.
/// Hiçbir yöntem geçersiz girdide istisna fırlatmaz: sorun bildirim olarak eklenir ve yöntem false döner. Böylece
/// doğrulama durmaz ve kullanıcı bütün hataları birlikte görür. Boş bırakılmış isteğe bağlı alan geçerlidir (true, değer null).
/// Sayı ayrıştırması makinenin kültürüne bağlı değildir.
/// </summary>
public static partial class HucreAyristirici
{
    /// <summary>Kredi, AKTS ve yuva alanlarının üst sınırı (<c>decimal(5,2)</c>).</summary>
    public const decimal KrediAktsEnCok = 999.99m;

    private const int KrediAktsOndalikBasamak = 2;
    private const int MesajdakiEnUzunDeger = 40;

    // Yalnızca ASCII rakamlar (\d Unicode rakamları da kabul ederdi), isteğe bağlı baştaki eksi ve tek bir ayraç;
    // ayracın iki yanında rakam olmalı. Binlik ayracı, "1e2", "+3", "3 5", ",5" ve "5," bu desene uymaz.
    [GeneratedRegex(@"^-?[0-9]+(?<ayrac>[.,](?<ondalik>[0-9]+))?$")]
    private static partial Regex OndalikDeseni();

    [GeneratedRegex(@"^-?[0-9]+$")]
    private static partial Regex TamSayiDeseni();

    /// <summary>
    /// Metin alanı: baş/son boşluk kırpılır, aradaki boşluklar korunur. Tam sayı olan sayısal hücre metne çevrilir
    /// (ör. Excel'in sayı olarak tuttuğu 3301101 gibi kodlar); kesirli sayı metin alanında hatadır.
    /// </summary>
    public static bool Metin(HucreDegeri hucre, HucreKonumu konum, AktarimBildirimleri bildirimler,
        bool zorunlu, int enCokUzunluk, out string? deger)
    {
        deger = null;
        if (!OnKontrol(hucre, konum, bildirimler, zorunlu, out var bos)) return false;
        if (bos) return true;

        string metin;
        if (hucre.Tur == HucreTuru.Sayi)
        {
            if (!SayiyiDecimaleCevir(hucre.Sayi!.Value, out var sayi) || sayi != decimal.Truncate(sayi))
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                    "Bu sütuna metin girilmelidir; kesirli bir sayı bulundu.");
                return false;
            }
            metin = sayi.ToString("0", CultureInfo.InvariantCulture);
        }
        else
        {
            metin = TurkceKarsilastirma.Kirp(hucre.Metin);
        }

        if (metin.Length > enCokUzunluk)
        {
            bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                $"En fazla {enCokUzunluk} karakter olabilir; {metin.Length} karakter girildi.");
            return false;
        }

        deger = metin;
        return true;
    }

    /// <summary>
    /// Tam sayı alanı (yarıyıl, seçim sayısı, sıra, yıl). Ondalıklı değer sessizce tam sayıya çevrilmez, hatadır.
    /// Sayısal hücrede yalnızca kayan nokta kalıntısı olan değerler (ör. formülden 4,999999999999999) tam sayı sayılır.
    /// </summary>
    public static bool TamSayi(HucreDegeri hucre, HucreKonumu konum, AktarimBildirimleri bildirimler,
        bool zorunlu, int enAz, int enCok, out int? deger)
    {
        deger = null;
        if (!OnKontrol(hucre, konum, bildirimler, zorunlu, out var bos)) return false;
        if (bos) return true;

        decimal sayi;
        if (hucre.Tur == HucreTuru.Sayi)
        {
            if (!SayiyiDecimaleCevir(hucre.Sayi!.Value, out sayi))
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, "Sayı geçerli aralıkta değil.");
                return false;
            }
        }
        else
        {
            var metin = TurkceKarsilastirma.Kirp(hucre.Metin);
            if (!TamSayiDeseni().IsMatch(metin)
                || !decimal.TryParse(metin, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out sayi))
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                    $"'{Kisalt(metin)}' bir tam sayı değil.");
                return false;
            }
        }

        if (sayi != decimal.Truncate(sayi))
        {
            bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                $"Tam sayı olmalıdır; {Yaz(sayi)} girildi.");
            return false;
        }
        if (sayi < enAz)
        {
            bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, $"En az {enAz} olmalıdır; {Yaz(sayi)} girildi.");
            return false;
        }
        if (sayi > enCok)
        {
            bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, $"En fazla {enCok} olabilir; {Yaz(sayi)} girildi.");
            return false;
        }

        deger = (int)sayi;
        return true;
    }

    /// <summary>
    /// Kredi, AKTS, yuva kredisi ve yuva AKTS: 0 ile 999,99 arası, en fazla 2 ondalık basamak; yuvarlama yapılmaz.
    /// Metin hücresinde virgül ve nokta ondalık ayracıdır; ondalık kısmın basamak sayısı yazıldığı gibi sayılır
    /// ("1.000" binlik ayracı olarak okunmaz, 3 ondalık basamak olarak reddedilir).
    /// Sayısal hücrede double, en fazla 15 anlamlı basamakla decimal'e çevrilir; böylece 0,30000000000000004 gibi
    /// kayan nokta kalıntıları 0,3 olur, gerçekten girilmiş 3,456 ise 3 ondalık basamak olarak kalır ve reddedilir.
    /// </summary>
    public static bool KrediAkts(HucreDegeri hucre, HucreKonumu konum, AktarimBildirimleri bildirimler,
        bool zorunlu, out decimal? deger)
    {
        deger = null;
        if (!OnKontrol(hucre, konum, bildirimler, zorunlu, out var bos)) return false;
        if (bos) return true;

        decimal sayi;
        if (hucre.Tur == HucreTuru.Sayi)
        {
            if (!SayiyiDecimaleCevir(hucre.Sayi!.Value, out sayi))
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, "Sayı geçerli aralıkta değil.");
                return false;
            }
            if (decimal.Round(sayi, KrediAktsOndalikBasamak) != sayi)
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                    $"En fazla {KrediAktsOndalikBasamak} ondalık basamak olabilir; {Yaz(sayi)} girildi.");
                return false;
            }
        }
        else
        {
            var metin = TurkceKarsilastirma.Kirp(hucre.Metin);
            var eslesme = OndalikDeseni().Match(metin);
            if (!eslesme.Success)
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                    $"'{Kisalt(metin)}' geçerli bir sayı değil. Yalnızca rakam ve tek bir ondalık ayracı (virgül veya nokta) kullanılabilir.");
                return false;
            }

            var ondalik = eslesme.Groups["ondalik"];
            if (ondalik.Success && ondalik.Length > KrediAktsOndalikBasamak)
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                    $"En fazla {KrediAktsOndalikBasamak} ondalık basamak olabilir; '{Kisalt(metin)}' girildi.");
                return false;
            }

            var normal = ondalik.Success ? metin.Replace(',', '.') : metin;
            if (!decimal.TryParse(normal, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out sayi))
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, "Sayı geçerli aralıkta değil.");
                return false;
            }
        }

        if (sayi < 0)
        {
            bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, $"Sıfırdan küçük olamaz; {Yaz(sayi)} girildi.");
            return false;
        }
        if (sayi > KrediAktsEnCok)
        {
            bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
                $"En fazla {Yaz(KrediAktsEnCok)} olabilir; {Yaz(sayi)} girildi.");
            return false;
        }

        deger = sayi;
        return true;
    }

    /// <summary>
    /// Sabit listeden değer (ders türü, yaz okulu durumu, öğretim dili, havuz türü). Kırpılmış metin, seçeneklerle Türkçe
    /// kurallara göre büyük/küçük harfe duyarsız eşleştirilir; eş anlamlılar dönüştürülmez, listede olmayan değer hatadır.
    /// T değer türüyle sınırlıdır (enum veya kimlik): böylece boş hücre gerçekten null döner ve "Belirtilmedi",
    /// varsayılan 0 değeriyle karışmaz.
    /// </summary>
    public static bool ListeDegeri<T>(HucreDegeri hucre, HucreKonumu konum, AktarimBildirimleri bildirimler,
        bool zorunlu, IReadOnlyList<ListeSecenegi<T>> secenekler, out T? deger) where T : struct
    {
        ArgumentNullException.ThrowIfNull(secenekler);
        deger = null;
        if (!OnKontrol(hucre, konum, bildirimler, zorunlu, out var bos)) return false;
        if (bos) return true;

        var metin = hucre.Tur == HucreTuru.Sayi
            ? hucre.Sayi!.Value.ToString(CultureInfo.InvariantCulture)
            : TurkceKarsilastirma.Kirp(hucre.Metin);

        foreach (var secenek in secenekler)
        {
            if (TurkceKarsilastirma.Esit(metin, secenek.Ad))
            {
                deger = secenek.Deger;
                return true;
            }
        }

        bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun,
            $"'{Kisalt(metin)}' geçerli bir değer değil. Geçerli değerler: {string.Join(", ", secenekler.Select(s => s.Ad))}.");
        return false;
    }

    // Excel hata hücresini ve boş zorunlu alanı her ayrıştırıcıda aynı biçimde ele alır.
    private static bool OnKontrol(HucreDegeri hucre, HucreKonumu konum, AktarimBildirimleri bildirimler,
        bool zorunlu, out bool bos)
    {
        ArgumentNullException.ThrowIfNull(hucre);
        ArgumentNullException.ThrowIfNull(bildirimler);
        bos = false;

        if (hucre.Tur == HucreTuru.Hata)
        {
            bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, hucre.HataMesaji!);
            return false;
        }
        if (hucre.BosMu)
        {
            if (zorunlu)
            {
                bildirimler.HataEkle(konum.Sayfa, konum.Satir, konum.Sutun, "Bu alan boş bırakılamaz.");
                return false;
            }
            bos = true;
        }
        return true;
    }

    // double → decimal: dönüşüm en fazla 15 anlamlı basamak tutar; ikili gösterimden kalan kalıntılar böylece silinir.
    private static bool SayiyiDecimaleCevir(double sayi, out decimal sonuc)
    {
        sonuc = 0;
        if (!double.IsFinite(sayi) || Math.Abs(sayi) >= (double)decimal.MaxValue) return false;
        sonuc = (decimal)sayi;
        return true;
    }

    // Kullanıcıya gösterilen sayılar Türkçe biçimde (virgül ayraçlı) yazılır.
    private static string Yaz(decimal sayi) => sayi.ToString("0.############################", CultureInfo.GetCultureInfo("tr-TR"));

    private static string Kisalt(string metin) =>
        metin.Length <= MesajdakiEnUzunDeger ? metin : string.Concat(metin.AsSpan(0, MesajdakiEnUzunDeger), "…");
}
