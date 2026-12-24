using Intibak.Web.Domain;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Veritabanındaki referans listeleri (öğretim dilleri, havuz türleri): kabul edilen ad ve kaydın kimliği.
/// Satır doğrulaması veritabanına bağlanmaz; listeler kaydetme adımında (B4) veritabanından okunup buraya verilir.
/// Bilinmeyen dil veya tür oluşturulmaz, hatadır (proje notları §10).
/// </summary>
public sealed record MufredatReferanslari(
    IReadOnlyList<ListeSecenegi<int>> OgretimDilleri,
    IReadOnlyList<ListeSecenegi<int>> HavuzTurleri);

public sealed record AktarilacakDers(
    string Kod,
    string Ad,
    byte? Yariyil,
    decimal Kredi,
    decimal Akts,
    int OgretimDiliId,
    DersTuru Tur,
    YazOkuluDurumu? YazOkulu,
    int? Sira,
    string? Icerik,
    byte? TeorikSaat = null,
    byte? UygulamaSaat = null);

public sealed record AktarilacakHavuz(string Kod, string Ad, int HavuzTuruId);

public sealed record AktarilacakSecimKurali(
    string HavuzKodu,
    byte Yariyil,
    byte SecimSayisi,
    decimal? YuvaKredisi,
    decimal? YuvaAkts,
    int Sira);

public sealed record AktarilacakHavuzDersi(string HavuzKodu, string DersKodu);

/// <summary>
/// Satır doğrulamasından hatasız geçmiş müfredat. Yalnızca hiç hata yoksa oluşur; kaydetme adımı (B4) bunu tek
/// transaction'da yeni ve geçersiz (<c>Gecerli = 0</c>) bir müfredat olarak yazar. Kodlar dosyada yazıldığı gibidir
/// (kırpılmış); bağlantılar kodla kurulur ve kodlar Türkçe kurallarla büyük/küçük harfe duyarsız eşleşir.
/// </summary>
public sealed record AktarilacakMufredat(
    string Ad,
    short? YazOkuluYili,
    IReadOnlyList<AktarilacakDers> Dersler,
    IReadOnlyList<AktarilacakHavuz> Havuzlar,
    IReadOnlyList<AktarilacakSecimKurali> SecimKurallari,
    IReadOnlyList<AktarilacakHavuzDersi> HavuzDersleri,
    IReadOnlyList<AktarilacakKaynakFarki> KaynakFarklari);

/// <summary>
/// Bir dersin bir alanında esas kaynak ile karşı kaynak arasındaki fark (<see cref="DersKaynakFarki"/>). Esas değer,
/// dersin dosyadaki değeriyle aynıdır (doğrulamada denetlenir); karşı değer yalnızca kayıt altına alınır.
/// </summary>
public sealed record AktarilacakKaynakFarki(
    string DersKodu,
    KaynakFarkiAlani Alan,
    string EsasKaynak,
    string EsasDeger,
    string KarsiKaynak,
    string KarsiDeger,
    string? Aciklama);
