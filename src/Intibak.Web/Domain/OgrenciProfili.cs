namespace Intibak.Web.Domain;

/// <summary>
/// Öğrencinin kendisinin girdiği profil bilgileri (Yönerge Md. 5). Öğrenci no, ad soyad ve kurumsal e-posta öğrenci
/// kaydından gelir ve <see cref="Kullanici"/> üzerindedir; öğrenci bunları değiştiremez. Profil her başvuruda kullanılır.
/// Her kullanıcının en fazla bir profili vardır (anahtar kullanıcı kimliğidir).
/// </summary>
public class OgrenciProfili
{
    public required string KullaniciId { get; set; }

    public Kullanici Kullanici { get; set; } = null!;

    /// <summary>Cep telefonu; başında 0 olmadan 10 rakam (5XXXXXXXXX).</summary>
    public required string CepTelefonu { get; set; }

    public GirisTuru GirisTuru { get; set; }

    /// <summary>Bölüme giriş yılı.</summary>
    public short GirisYili { get; set; }

    public OgretimTuru OgretimTuru { get; set; }

    /// <summary>Son kaydedildiği an (UTC).</summary>
    public DateTime GuncellenmeZamani { get; set; }
}

/// <summary>Bölüme giriş türü (Yönerge Md. 5). Sayısal saklanır; değerler değiştirilmez.</summary>
public enum GirisTuru : byte
{
    Yks = 1,
    DikeyGecis = 2,
    KurumlarArasiYatayGecis = 3,
    KurumIciYatayGecis = 4,
    MerkeziYerlestirme = 5,
    Af = 6
}

/// <summary>
/// Öğretim türü. Fakültede yalnızca normal öğretim vardır (kullanıcı kararı, 29.10.2026); alan, ileride başka tür
/// eklenirse veri modelini değiştirmemek için tutulur.
/// </summary>
public enum OgretimTuru : byte
{
    Normal = 1
}
