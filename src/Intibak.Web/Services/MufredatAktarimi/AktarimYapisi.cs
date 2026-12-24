namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Yapı doğrulamasından geçmiş bir tablo sayfası: şablon sütunlarının dosyadaki konumları ve boş olmayan veri satırları.
/// Satır doğrulaması (B2.4) hücrelere şablondaki sütun adıyla erişir; dosyadaki sütun sırası önemsizdir.
/// </summary>
public sealed class TabloSayfasi
{
    private readonly IReadOnlyDictionary<string, int> _sutunIndeksleri;

    public TabloSayfasi(string ad, IReadOnlyDictionary<string, int> sutunIndeksleri, IReadOnlyList<AktarimSatiri> veriSatirlari)
    {
        Ad = ad;
        _sutunIndeksleri = sutunIndeksleri;
        VeriSatirlari = veriSatirlari;
    }

    /// <summary>Bildirimlerde gösterilen sayfa adı (şablondaki ad).</summary>
    public string Ad { get; }

    /// <summary>Tanınan sütunlarının en az birinde değer olan satırlar, dosyadaki sırasıyla. Satır sırası buna göre verilir.</summary>
    public IReadOnlyList<AktarimSatiri> VeriSatirlari { get; }

    public bool SutunVar(string sutun) => _sutunIndeksleri.ContainsKey(sutun);

    /// <summary>Şablondaki sütunun hücresi; isteğe bağlı sütun dosyada yoksa boş hücre döner.</summary>
    public HucreDegeri Hucre(AktarimSatiri satir, string sutun) =>
        _sutunIndeksleri.TryGetValue(sutun, out var indeks) ? satir.Hucre(indeks) : HucreDegeri.Bos;

    public HucreKonumu Konum(AktarimSatiri satir, string sutun) => new(Ad, satir.ExcelSatirNo, sutun);
}

/// <summary><c>Müfredat</c> sayfasındaki bir alanın ham değeri ve Excel satır numarası.</summary>
public sealed record MufredatAlani(HucreDegeri Deger, int ExcelSatirNo);

/// <summary>
/// Yapı doğrulamasının çıktısı. Yalnızca hiçbir yapı hatası yoksa oluşur; değerler henüz ayrıştırılmamıştır.
/// </summary>
public sealed class AktarimYapisi(
    IReadOnlyDictionary<string, MufredatAlani> mufredatAlanlari,
    TabloSayfasi dersler,
    TabloSayfasi secmeliHavuzlar,
    TabloSayfasi secimKurallari,
    TabloSayfasi havuzDersleri,
    TabloSayfasi? kaynakFarklari = null)
{
    /// <summary>Şablondaki alan adıyla (ör. <see cref="MufredatSablonu.MufredatAdiAlani"/>); dosyada olmayan alan sözlükte yoktur.</summary>
    public IReadOnlyDictionary<string, MufredatAlani> MufredatAlanlari { get; } = mufredatAlanlari;

    public TabloSayfasi Dersler { get; } = dersler;
    public TabloSayfasi SecmeliHavuzlar { get; } = secmeliHavuzlar;
    public TabloSayfasi SecimKurallari { get; } = secimKurallari;
    public TabloSayfasi HavuzDersleri { get; } = havuzDersleri;

    /// <summary>İsteğe bağlı "Kaynak Farkları" sayfası; dosyada yoksa null.</summary>
    public TabloSayfasi? KaynakFarklari { get; } = kaynakFarklari;
}
