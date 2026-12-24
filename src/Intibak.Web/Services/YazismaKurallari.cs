namespace Intibak.Web.Services;

/// <summary>
/// Gelen yazı ve üst yazı işlemlerinin veritabanına bağlı olmayan denetimleri (tarih, sayı, sürüm damgası).
/// <see cref="YazismaServisi"/> bunları kullanır; iletiler kullanıcıya olduğu gibi gösterilir.
/// </summary>
public static class YazismaKurallari
{
    /// <summary>Gelen yazı sayısının en uzun hâli (GelenYazilar.Sayi).</summary>
    public const int SayiEnUzun = 80;

    public const string Degisti = "Kayıt değişti veya seçim geçersiz. Listeyi yenileyip tekrar deneyin.";
    public const string GelenEksik = "Yazı sayısını, geçerli bir tarihi ve en az bir başvuruyu girin.";
    public const string UstTarihHatali = "Toplantı tarihini, saatini ve yazı tarihini kontrol edin.";
    public const string UstSecimYok = "Kararı hazır en az bir başvuru seçin.";
    public const string UstGelenOncesi = "Üst yazı tarihi gelen yazıdan önce olamaz.";

    /// <summary>Gelen yazı girdisi; <paramref name="sayi"/> kırpılmış olarak verilir. Sorun yoksa <c>null</c>.</summary>
    public static string? GelenHatasi(string? sayi, DateOnly tarih, DateOnly bugun, int secimSayisi) =>
        string.IsNullOrEmpty(sayi) || sayi.Length > SayiEnUzun || sayi.Any(char.IsControl)
        || tarih == default || tarih > bugun || secimSayisi == 0
            ? GelenEksik
            : null;

    /// <summary>
    /// Üst yazı girdisi: toplantı yazıdan sonra, yazı bugünden sonra olamaz; saat ve en az bir seçim gerekir.
    /// Sorun yoksa <c>null</c>.
    /// </summary>
    public static string? UstYaziHatasi(DateOnly tarih, DateOnly toplanti, TimeOnly? saat, DateOnly bugun, int secimSayisi)
    {
        if (tarih == default || toplanti == default || toplanti > tarih || tarih > bugun || saat == null) return UstTarihHatali;
        return secimSayisi == 0 ? UstSecimYok : null;
    }

    /// <summary>Üst yazı, ilgi tutulan gelen yazılardan önceki bir tarihi taşıyamaz. Sorun yoksa <c>null</c>.</summary>
    public static string? IlgiHatasi(IEnumerable<DateOnly> gelenTarihleri, DateOnly yaziTarihi) =>
        gelenTarihleri.Any(t => t > yaziTarihi) ? UstGelenOncesi : null;

    /// <summary>
    /// Formdan gelen <c>"kimlik:sürüm"</c> seçimlerini ayırır. Biçim bozuksa veya bir kimlik tekrarlanıyorsa
    /// <c>null</c> (seçim bütünüyle reddedilir).
    /// </summary>
    public static Dictionary<int, string>? SecimAyir(IEnumerable<string?> secim)
    {
        var surumler = new Dictionary<int, string>();
        foreach (var deger in secim)
        {
            var parca = deger?.Split(':');
            if (parca?.Length != 2 || !int.TryParse(parca[0], out int id) || !surumler.TryAdd(id, parca[1])) return null;
        }
        return surumler;
    }

    /// <summary>Ekrandan gelen sürüm, kaydın güncel sürüm damgasıyla (büyük harfli onaltılık) birebir aynı mı.</summary>
    public static bool SurumUyuyorMu(byte[] damga, string? surum) => Convert.ToHexString(damga) == surum;
}
