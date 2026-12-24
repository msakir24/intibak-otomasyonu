namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Doğrulamanın girdisi: içe aktarılan dosyanın sayfaları. Excel'e bağlı değildir; testler bu modeli doğrudan kurar.
/// </summary>
public sealed class AktarimDosyasi(IReadOnlyList<AktarimSayfasi> sayfalar)
{
    public IReadOnlyList<AktarimSayfasi> Sayfalar { get; } = sayfalar ?? throw new ArgumentNullException(nameof(sayfalar));
}

/// <summary>
/// Bir sayfa: ilk satırdaki başlıklar ve altındaki veri satırları. Başlıklar ham metindir; eşleştirme doğrulamada yapılır.
/// Hücreler başlıklarla aynı sütun sırasındadır.
/// </summary>
public sealed class AktarimSayfasi
{
    public AktarimSayfasi(string ad, IReadOnlyList<string> basliklar, IReadOnlyList<AktarimSatiri> satirlar, int baslikSatirNo = 1)
    {
        ArgumentNullException.ThrowIfNull(ad);
        ArgumentNullException.ThrowIfNull(basliklar);
        ArgumentNullException.ThrowIfNull(satirlar);
        ArgumentOutOfRangeException.ThrowIfLessThan(baslikSatirNo, 1);

        Ad = ad;
        Basliklar = basliklar;
        Satirlar = satirlar;
        BaslikSatirNo = baslikSatirNo;
    }

    public string Ad { get; }
    public IReadOnlyList<string> Basliklar { get; }
    public IReadOnlyList<AktarimSatiri> Satirlar { get; }

    /// <summary>Başlık satırının Excel'deki numarası; hata raporlarında kullanılır.</summary>
    public int BaslikSatirNo { get; }
}

/// <summary>
/// Bir veri satırı. Satır numarası Excel'de görünen numaradır (boş satırlar atlansa da değişmez); hata raporları bunu gösterir.
/// </summary>
public sealed class AktarimSatiri
{
    public AktarimSatiri(int excelSatirNo, IReadOnlyList<HucreDegeri> hucreler)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(excelSatirNo, 1);
        ArgumentNullException.ThrowIfNull(hucreler);

        ExcelSatirNo = excelSatirNo;
        Hucreler = hucreler;
    }

    public int ExcelSatirNo { get; }
    public IReadOnlyList<HucreDegeri> Hucreler { get; }

    /// <summary>Bütün hücreleri boş olan satır; doğrulamada atlanır ve sıra hesabına katılmaz.</summary>
    public bool BosMu => Hucreler.All(h => h.BosMu);

    /// <summary>Verilen sütundaki hücre. Satır kısa kalmışsa (Excel sondaki boş hücreleri vermeyebilir) boş hücre döner.</summary>
    public HucreDegeri Hucre(int sutunIndeksi)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sutunIndeksi);
        return sutunIndeksi < Hucreler.Count ? Hucreler[sutunIndeksi] : HucreDegeri.Bos;
    }
}
