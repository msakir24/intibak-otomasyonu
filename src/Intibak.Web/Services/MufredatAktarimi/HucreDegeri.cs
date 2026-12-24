namespace Intibak.Web.Services.MufredatAktarimi;

public enum HucreTuru
{
    Bos,
    Metin,
    Sayi,
    Hata
}

/// <summary>
/// Bir tablo hücresinin ham değeri. Excel'den bağımsızdır: Excel okuyucu (Aşama B3) hücreleri bu türe çevirir,
/// doğrulama yalnızca bu türle çalışır. Değer burada yorumlanmaz; kırpma ve ayrıştırma doğrulamanın işidir.
/// </summary>
public sealed record HucreDegeri
{
    private HucreDegeri(HucreTuru tur, string? metin, double? sayi)
    {
        Tur = tur;
        Metin = metin;
        Sayi = sayi;
    }

    public HucreTuru Tur { get; }

    /// <summary>Metin hücresinin içeriği ya da Excel hata kodu (ör. "#N/A"); diğer türlerde null.</summary>
    public string? Metin { get; }

    /// <summary>Sayısal hücrenin değeri; Excel sayıları kayan noktalı tuttuğu için double.</summary>
    public double? Sayi { get; }

    /// <summary>Boş hücre ya da yalnızca boşluk içeren metin.</summary>
    public bool BosMu => Tur == HucreTuru.Bos || (Tur == HucreTuru.Metin && string.IsNullOrWhiteSpace(Metin));

    public static HucreDegeri Bos { get; } = new(HucreTuru.Bos, null, null);

    public static HucreDegeri MetinOlarak(string metin) =>
        new(HucreTuru.Metin, metin ?? throw new ArgumentNullException(nameof(metin)), null);

    public static HucreDegeri SayiOlarak(double sayi) =>
        double.IsFinite(sayi)
            ? new(HucreTuru.Sayi, null, sayi)
            : throw new ArgumentOutOfRangeException(nameof(sayi), "Hücre sayısı sonlu olmalıdır.");

    public static HucreDegeri HataOlarak(string hataKodu) =>
        string.IsNullOrWhiteSpace(hataKodu)
            ? throw new ArgumentException("Excel hata kodu boş olamaz.", nameof(hataKodu))
            : new(HucreTuru.Hata, hataKodu, null) { HataMesaji = $"Hücrede Excel hata değeri var ({hataKodu}). Formülü veya değeri düzeltin." };

    /// <summary>Hata türündeki hücrenin kullanıcıya gösterilecek açıklaması; diğer türlerde null.</summary>
    public string? HataMesaji { get; private init; }

    /// <summary>
    /// Excel hatası olmayan ama güvenle yorumlanamayan hücre (ör. Excel'in tarihe çevirdiği "3.5"). Değer tahmin edilmez;
    /// doğrulama, hücreyi verilen açıklamayla hata olarak raporlar.
    /// </summary>
    public static HucreDegeri Okunamadi(string neden, string mesaj) => HataOlarak(neden) with { HataMesaji = mesaj };
}
