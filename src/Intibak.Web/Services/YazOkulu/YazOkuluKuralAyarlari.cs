using Intibak.Web.Domain;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>Bir yaz dönemindeki ders, kredi ve AKTS üst sınırları (Md. 18; R-Y Md. 9/2). Sınır değeri aşım sayılmaz.</summary>
public sealed record DonemlikSinir(int Ders, decimal Kredi, decimal Akts);

/// <summary>Birikimli sınırdaki "16 kredi-saat veya 24 AKTS" ifadesinin uygulanış biçimi (Md. 18, Karar Y-5).</summary>
public enum BirikimliSinirYorumu
{
    /// <summary>İkisinden biri aşılırsa uyuşmazlık (sıkı yorum).</summary>
    BiriAsilirsa,

    /// <summary>Yalnızca ikisi birden aşılırsa uyuşmazlık.</summary>
    IkisiBirdenAsilirsa,

    YalnizcaKredi,
    YalnizcaAkts,
}

/// <summary>
/// Yaz okulu kurallarının bütün sınır ve tercihleri; başka yerde sabit değer yazılmaz. Kural ayarları ekranı (AŞ6)
/// gelene kadar değerler burada sabittir. "Önerilen varsayılan" diye işaretlenenlerin resmî dayanağı yoktur veya karar
/// kullanıcı onayı bekler (Y-* kararları). P-Y = proje yönergesi, R-Y = SÜ Yaz Okulu Yönergesi.
/// </summary>
public sealed record YazOkuluKuralAyarlari
{
    public static YazOkuluKuralAyarlari Varsayilan { get; } = new();

    /// <summary>P-Y Md. 18, R-Y Md. 9/2.</summary>
    public DonemlikSinir DonemlikSinir { get; init; } = new(4, 16m, 24m);

    /// <summary>"Bu derslerle mezun olacağım" beyanı varsa (P-Y Md. 18, R-Y Md. 9/2).</summary>
    public DonemlikSinir MezuniyetSiniri { get; init; } = new(5, 20m, 30m);

    /// <summary>Öğrenim süresince başka üniversitelerden (P-Y Md. 18, R-Y Md. 10/2). Mezuniyet istisnası yoktur.</summary>
    public decimal BirikimliKredi { get; init; } = 16m;

    public decimal BirikimliAkts { get; init; } = 24m;

    /// <summary>Önerilen varsayılan (Karar Y-5).</summary>
    public BirikimliSinirYorumu BirikimliYorum { get; init; } = BirikimliSinirYorumu.BiriAsilirsa;

    /// <summary>Not yükseltmede mevcut not bundan düşük olmalıdır (P-Y Md. 18, R-Y Md. 9/3).</summary>
    public HarfNotu NotYukseltmeEsigi { get; init; } = HarfNotu.BB;

    /// <summary>Üst yarıyıldan ders için en düşük GANO (R-Y Md. 9/4).</summary>
    public decimal UstYariyilEnAzGano { get; init; } = 3.00m;

    /// <summary>Üst yarıyıllardan en çok bu kadar güz ve bu kadar bahar dersi (R-Y Md. 9/4).</summary>
    public int UstYariyilDersSayisi { get; init; } = 2;

    /// <summary>Yalnızca bir üst sınıftan ders (R-Y Md. 9/4).</summary>
    public int UstSinifFarki { get; init; } = 1;

    /// <summary>
    /// Karşılaştırılan puan türü (P-Y Md. 26). DGS tablosunda da aynı tür aranır; bölüm için doğruluğu resmî program
    /// bilgisiyle doğrulanmalıdır (Karar Y-2).
    /// </summary>
    public OsymPuanTuru EsasPuanTuru { get; init; } = OsymPuanTuru.Say;

    /// <summary>Karşı programın öğrencinin yılında puanı yoksa yüklü en son yıl kullanılır. P-Y Md. 26; R-Y'de yok.</summary>
    public bool EnSonYilKullanilir { get; init; } = true;

    /// <summary>Vakıf üniversitesinde burssuz puan esas alınır. P-Y Md. 26; R-Y'de yok.</summary>
    public bool VakiftaBurssuzEsas { get; init; } = true;

    /// <summary>"Uygun" görüşünde içerik eşdeğerliğinin değerlendirildiği işaretlenmelidir. Önerilen varsayılan (Karar Y-16).</summary>
    public bool IcerikOnayiZorunlu { get; init; } = true;

    public DonemlikSinir DonemSiniri(bool mezuniyetBeyani) => mezuniyetBeyani ? MezuniyetSiniri : DonemlikSinir;
}
