using System.Text.RegularExpressions;

namespace Intibak.Web.Services.Ciktilar;

public sealed record KomisyonImzasi(string Unvan, string AdSoyad, bool Baskan, string Eposta)
{
    public string Ad => $"{Unvan} {AdSoyad}";
    public string Gorev => Baskan ? "Komisyon Başkanı" : "Komisyon Üyesi";
}

public sealed record BelgeSablonu(string Baslik, string Govde, string Imza, string Ekler)
{
    public const int BaslikSiniri = 400;
    public const int GovdeSiniri = 2400;
    public const int ImzaSiniri = 400;
    public const int EklerSiniri = 600;
    public const string BaskanDegiskeni = "{KOMISYON_BASKANI}";

    public static BelgeSablonu Varsayilan { get; } = new(
        "T.C.\nSELÇUK ÜNİVERSİTESİ\nTeknoloji Fakültesi\nBilgisayar Mühendisliği Bölüm Başkanlığı",
        "{DONEM} döneminde bölümümüze yapılan muafiyet ve intibak başvuruları bölüm komisyonunca değerlendirilmiştir. " +
        "Değerlendirme sonuçları aşağıda özetlenmiş, öğrenci bazında düzenlenen komisyon kararları ekte sunulmuştur.\n" +
        "Bilgilerinizi ve gereğini arz ederim.",
        BaskanDegiskeni, "Ek: {EK_SAYISI} komisyon kararı");

    public static IReadOnlyList<string> Degiskenler { get; } = Array.AsReadOnly(new[]
    {
        "{TOPLANTI_TARIHI}", "{TOPLANTI_SAATI}", "{GECIS_TURU}", "{YAZI_TARIHI}", "{EK_SAYISI}",
        "{OGRENCI_SAYISI}", "{GELEN_YAZILAR}", BaskanDegiskeni, "{DONEM}",
    });

    private static readonly Regex Degisken = new(@"\{[^{}]*\}|[{}]", RegexOptions.NonBacktracking);

    public static bool GecerliMi(string metin, int sinir) =>
        metin.Length > 0 && metin.Length <= sinir && !metin.Any(c => c is '<' or '>' || (char.IsControl(c) && c != '\n'))
        && Degisken.Matches(metin).All(m => Degiskenler.Contains(m.Value));

    internal BelgeSablonu Doldur(IReadOnlyDictionary<string, string> degerler)
    {
        string Degistir(string metin) => Degisken.Replace(metin, m => degerler[m.Value]);
        return new(Degistir(Baslik), Degistir(Govde), Degistir(Imza), Degistir(Ekler));
    }
}

public sealed record BelgeAyarlariIcerigi(BelgeSablonu Sablon, IReadOnlyList<KomisyonImzasi> Uyeler)
{
    public const int UyeSiniri = 12;
    public static BelgeAyarlariIcerigi Varsayilan { get; } = new(BelgeSablonu.Varsayilan, []);
    public KomisyonImzasi? Baskan => Uyeler.SingleOrDefault(u => u.Baskan);
}
