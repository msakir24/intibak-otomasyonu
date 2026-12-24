using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Tests.MufredatAktarimi;

/// <summary>
/// SENTETİK TEST VERİSİ. Testler için şablona uygun tablolar kurar; kodlar ve adlar (TST101, HVZ-T…) gerçek bir
/// müfredata ait değildir. Veri satırları Excel'deki gibi 2. satırdan başlar.
/// </summary>
internal static class SentetikTablo
{
    public static HucreDegeri H(object? deger) => deger switch
    {
        null => HucreDegeri.Bos,
        HucreDegeri hucre => hucre,
        string metin => HucreDegeri.MetinOlarak(metin),
        int sayi => HucreDegeri.SayiOlarak(sayi),
        double sayi => HucreDegeri.SayiOlarak(sayi),
        _ => throw new ArgumentException($"Desteklenmeyen hücre türü: {deger.GetType()}"),
    };

    /// <summary>Satırlar 2'den başlayarak numaralanır; <c>null</c> satır, Excel'deki tamamen boş bir satırdır.</summary>
    public static AktarimSayfasi Sayfa(string ad, string[] basliklar, params object?[]?[] satirlar) =>
        new(ad, basliklar, satirlar
            .Select((satir, i) => new AktarimSatiri(i + 2, (satir ?? []).Select(H).ToList()))
            .ToList());

    public static AktarimSayfasi MufredatSayfasi(params (string Alan, object? Deger)[] alanlar) =>
        Sayfa(MufredatSablonu.MufredatSayfasi, [MufredatSablonu.AlanBasligi, MufredatSablonu.DegerBasligi],
            alanlar.Select(a => new object?[] { a.Alan, a.Deger }).ToArray());

    public static string[] Basliklar(SablonSayfasi sablon) => sablon.Sutunlar.Select(s => s.Ad).ToArray();

    /// <summary>Şablonun bütün sayfalarını ve sütunlarını içeren, her sayfada bir satırlık en küçük geçerli yapı.</summary>
    public static List<AktarimSayfasi> GecerliSayfalar() =>
    [
        MufredatSayfasi((MufredatSablonu.MufredatAdiAlani, "TEST MÜFREDATI (sentetik)"), (MufredatSablonu.YazOkuluYiliAlani, 2026)),
        Sayfa(MufredatSablonu.Dersler.Ad, Basliklar(MufredatSablonu.Dersler),
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null]),
        Sayfa(MufredatSablonu.SecmeliHavuzlar.Ad, Basliklar(MufredatSablonu.SecmeliHavuzlar),
            ["HVZ-T", "Sentetik Havuz", "Teknik"]),
        Sayfa(MufredatSablonu.SecimKurallari.Ad, Basliklar(MufredatSablonu.SecimKurallari),
            ["HVZ-T", 5, 1, null, null, null]),
        Sayfa(MufredatSablonu.HavuzDersleri.Ad, Basliklar(MufredatSablonu.HavuzDersleri),
            ["HVZ-T", "TST301"]),
    ];

    public static AktarimDosyasi Dosya(IEnumerable<AktarimSayfasi> sayfalar) => new(sayfalar.ToList());

    /// <summary>Geçerli yapıda adı verilen sayfayı değiştirir (yeni sayfa null ise sayfayı çıkarır).</summary>
    public static AktarimDosyasi GecerliDosyaIle(string sayfaAdi, AktarimSayfasi? yeniSayfa)
    {
        var sayfalar = GecerliSayfalar();
        var indeks = sayfalar.FindIndex(s => s.Ad == sayfaAdi);
        if (yeniSayfa is null) sayfalar.RemoveAt(indeks);
        else sayfalar[indeks] = yeniSayfa;
        return Dosya(sayfalar);
    }
}
