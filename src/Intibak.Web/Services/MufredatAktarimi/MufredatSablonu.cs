namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>Şablondaki bir sütun. <c>Gerekli</c>: sütun dosyada bulunmak zorundadır (değerinin zorunlu olup olmadığı ayrı kuraldır).</summary>
public sealed record SablonSutunu(string Ad, bool Gerekli);

/// <summary>Satır başına bir kayıt içeren şablon sayfası (Dersler, Seçmeli Havuzlar, Seçim Kuralları, Havuz Dersleri).</summary>
public sealed record SablonSayfasi(string Ad, IReadOnlyList<SablonSutunu> Sutunlar);

/// <summary>
/// Müfredat Excel şablonunun tek tanımı (proje notları §10). Sayfa, sütun ve alan adları yalnızca buradan okunur.
/// Değeri zorunlu veya koşullu olan sütunlar dosyada bulunmak zorundadır; isteğe bağlı sütunlar eksikse boş sayılır.
/// </summary>
public static class MufredatSablonu
{
    public const string MufredatSayfasi = "Müfredat";
    public const string AciklamaSayfasi = "Açıklama";

    // Müfredat sayfası: Alan / Değer biçimi
    public const string AlanBasligi = "Alan";
    public const string DegerBasligi = "Değer";
    public const string MufredatAdiAlani = "Müfredat adı";
    public const string YazOkuluYiliAlani = "Yaz okulu yılı";

    public const string DersKodu = "Ders kodu";
    public const string DersAdi = "Ders adı";
    public const string Yariyil = "Yarıyıl";
    public const string Kredi = "Kredi";
    public const string Akts = "AKTS";
    public const string OgretimDili = "Öğretim dili";
    public const string DersTuru = "Ders türü";
    public const string YazOkulu = "Yaz okulu";
    public const string Sira = "Sıra";
    public const string DersIcerigi = "Ders içeriği";
    public const string HavuzKodu = "Havuz kodu";
    public const string HavuzAdi = "Havuz adı";
    public const string HavuzTuru = "Havuz türü";
    public const string SecimSayisi = "Seçim sayısı";
    public const string YuvaKredisi = "Yuva kredisi";
    public const string YuvaAkts = "Yuva AKTS";
    public const string TeorikSaat = "Teorik saat";
    public const string UygulamaSaat = "Uygulama saat";
    public const string FarkAlani = "Alan";
    public const string EsasKaynak = "Esas kaynak";
    public const string EsasDeger = "Esas değer";
    public const string KarsiKaynak = "Karşı kaynak";
    public const string KarsiDeger = "Karşı değer";
    public const string FarkAciklamasi = "Açıklama";

    public static IReadOnlyList<string> MufredatAlanlari { get; } = [MufredatAdiAlani, YazOkuluYiliAlani];

    public static SablonSayfasi Dersler { get; } = new("Dersler",
    [
        new(DersKodu, true),
        new(DersAdi, true),
        new(Yariyil, true), // seçmelide boş olabilir ama zorunlu derslerde gerektiği için sütun bulunmalı
        new(Kredi, true),
        new(Akts, true),
        new(OgretimDili, true),
        new(DersTuru, true),
        new(YazOkulu, false),
        new(Sira, false),
        new(DersIcerigi, false),
        // Haftalık ders saatleri (resmî müfredat PDF'i); sonradan eklendi, mevcut dosyalarla uyum için sonda ve isteğe bağlı.
        new(TeorikSaat, false),
        new(UygulamaSaat, false),
    ]);

    public static SablonSayfasi SecmeliHavuzlar { get; } = new("Seçmeli Havuzlar",
    [
        new(HavuzKodu, true),
        new(HavuzAdi, true),
        new(HavuzTuru, true),
    ]);

    public static SablonSayfasi SecimKurallari { get; } = new("Seçim Kuralları",
    [
        new(HavuzKodu, true),
        new(Yariyil, true),
        new(SecimSayisi, true),
        new(YuvaKredisi, false),
        new(YuvaAkts, false),
        new(Sira, false),
    ]);

    public static SablonSayfasi HavuzDersleri { get; } = new("Havuz Dersleri",
    [
        new(HavuzKodu, true),
        new(DersKodu, true),
    ]);

    public static IReadOnlyList<SablonSayfasi> TabloSayfalari { get; } = [Dersler, SecmeliHavuzlar, SecimKurallari, HavuzDersleri];

    /// <summary>
    /// İsteğe bağlı sayfa: esas kaynak (müfredat PDF'i) ile başka bir kaynak (ör. Bologna) arasındaki farklar. Dosyada
    /// yoksa fark kaydı oluşmaz; varsa her satır doğrulanır ve esas değerin derstekiyle aynı olduğu denetlenir.
    /// </summary>
    public static SablonSayfasi KaynakFarklari { get; } = new("Kaynak Farkları",
    [
        new(DersKodu, true),
        new(FarkAlani, true),
        new(EsasKaynak, true),
        new(EsasDeger, true),
        new(KarsiKaynak, true),
        new(KarsiDeger, true),
        new(FarkAciklamasi, false),
    ]);
}
