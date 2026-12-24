using Intibak.Web.Domain;

namespace Intibak.Web.Services;

/// <summary>
/// Profil alanlarının deterministik kuralları (Yönerge Md. 5). Veritabanına bağlı değildir; testler doğrudan çağırır.
/// </summary>
public static class OgrenciProfiliKurallari
{
    /// <summary>
    /// Giriş yılının alt sınırı: Selçuk Üniversitesinin kuruluş yılı. Daha önceki bir yıl kesinlikle yanlıştır;
    /// fakültenin kendi kuruluş yılı doğrulanmadığı için daha dar bir sınır konmadı.
    /// </summary>
    public const int EnErkenGirisYili = 1975;

    public static IReadOnlyList<(GirisTuru Deger, string Ad)> GirisTurleri { get; } =
    [
        (GirisTuru.Yks, "YKS (ÖSYS)"),
        (GirisTuru.DikeyGecis, "Dikey geçiş (DGS)"),
        (GirisTuru.KurumlarArasiYatayGecis, "Kurumlar arası yatay geçiş (GANO)"),
        (GirisTuru.KurumIciYatayGecis, "Kurum içi yatay geçiş"),
        (GirisTuru.MerkeziYerlestirme, "Merkezi yerleştirme (Ek Madde 1)"),
        (GirisTuru.Af, "Af ile gelen (Geçici 85. madde)"),
    ];

    public static IReadOnlyList<(OgretimTuru Deger, string Ad)> OgretimTurleri { get; } =
    [
        (OgretimTuru.Normal, "Normal öğretim"),
    ];

    public static string Ad(GirisTuru tur) => GirisTurleri.First(g => g.Deger == tur).Ad;

    public static string Ad(OgretimTuru tur) => OgretimTurleri.First(o => o.Deger == tur).Ad;

    /// <summary>
    /// Cep telefonunu 10 rakama (5XXXXXXXXX) çevirir. Boşluk, tire, nokta ve parantez yok sayılır; başta 0, 90 veya +90
    /// kabul edilir. Türkiye cep telefonu biçimine uymayan değer için null döner (tahminle düzeltilmez).
    /// </summary>
    public static string? TelefonuNormallestir(string? girdi)
    {
        if (string.IsNullOrWhiteSpace(girdi)) return null;

        var metin = girdi.Trim();
        var arti = metin.StartsWith('+');
        if (arti) metin = metin[1..];

        var rakamlar = new List<char>(metin.Length);
        foreach (var c in metin)
        {
            if (c is >= '0' and <= '9') rakamlar.Add(c);
            else if (c is not (' ' or '-' or '.' or '(' or ')')) return null;
        }
        var s = new string(rakamlar.ToArray());

        if (arti)
        {
            if (!s.StartsWith("90")) return null;
            s = s[2..];
        }
        else if (s.Length == 12 && s.StartsWith("90")) s = s[2..];
        else if (s.Length == 11 && s.StartsWith('0')) s = s[1..];

        return s.Length == 10 && s[0] == '5' ? s : null;
    }

    /// <summary>Gösterim biçimi: 0 5XX XXX XX XX.</summary>
    public static string TelefonuBicimle(string normal) =>
        normal.Length == 10
            ? $"0 {normal[..3]} {normal[3..6]} {normal[6..8]} {normal[8..]}"
            : normal;

    public static bool GirisYiliGecerliMi(int yil, int buYil) => yil >= EnErkenGirisYili && yil <= buYil;
}
