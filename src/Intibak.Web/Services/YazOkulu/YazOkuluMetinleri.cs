using System.Globalization;
using Intibak.Web.Domain;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>
/// Modülün kullanıcıya görünen ortak metinleri. Resmî metin verilmedi (Karar Y-13); buradakiler taslaktır, yayından önce
/// kurumca onaylanmalıdır. Hiçbiri sonucu kesinleşmiş gibi göstermez (Md. 21).
/// </summary>
public static class YazOkuluMetinleri
{
    public static CultureInfo Tr { get; } = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Y17.14</summary>
    public const string TalepBilgisi = "Talep oluşturmanız dersi alabileceğiniz anlamına gelmez.";

    /// <summary>Y21.1; e-postada ve maskeli listede de kullanılır.</summary>
    public const string OnDegerlendirmeNotu =
        "Bu sonuç ön değerlendirme niteliğindedir. Ders alma izni, Bölüm Kurulunun olumlu görüşü ve Fakülte Yönetim Kurulu kararıyla verilir.";

    /// <summary>Y21.2</summary>
    public const string CcBilgisi = "Diğer üniversitelerden alınan derslerde CC altındaki notlar kabul edilmez.";

    /// <summary>YR10.1, Karar Y-19 (geçici).</summary>
    public const string OnceSelcukBilgisi = "Ders Selçuk Üniversitesinde açılıyorsa önce Selçuk Üniversitesinde alınmalıdır.";

    /// <summary>YR9.2, Karar Y-20 (geçici): ÖBİS verisi olmadığı için kontrol değil bilgidir.</summary>
    public const string TekrarBilgisi = "Yaz okulunda öncelikle tekrarlamak zorunda olduğunuz dersleri almalısınız.";

    /// <summary>YR10.2b; komisyon ekranında gösterilir.</summary>
    public const string IcerikHatirlatmasi =
        "Karşı dersin içeriği bölüm dersine eşdeğer olmalıdır. Sistem bunu hesaplamaz; komisyon değerlendirir.";

    /// <summary>Y20.3–5: liste biçimi resmî olarak belirlenene kadar her çıktıda yer alır (Karar Y-13).</summary>
    public const string TaslakBicim = "Taslak biçim: sütunlar ve maskeleme kurumca onaylanmamıştır.";

    public static string KontrolAdi(KontrolKodu kod) => kod switch
    {
        KontrolKodu.Kredi => "Kredi",
        KontrolKodu.OgretimDili => "Öğretim dili",
        KontrolKodu.TabanPuan => "Taban puan",
        KontrolKodu.BolumdeAcilma => "Bölümde açılma",
        KontrolKodu.NotYukseltme => "Not yükseltme",
        KontrolKodu.Staj => "Staj tarihleri",
        KontrolKodu.BaharKaydi => "Bahar yarıyılı kaydı",
        KontrolKodu.OnKosul => "Ön koşul",
        KontrolKodu.YillikVeyaBitirme => "Yıllık ders / bitirme çalışması",
        KontrolKodu.UstYariyil => "Üst yarıyıl dersi",
        KontrolKodu.DonemlikYuk => "Dönemlik yük",
        KontrolKodu.BirikimliYuk => "Birikimli yük",
        _ => throw new ArgumentOutOfRangeException(nameof(kod)),
    };

    public static string SonucAdi(KontrolSonucu sonuc) => sonuc switch
    {
        KontrolSonucu.Uygun => "Uygun görünüyor",
        KontrolSonucu.Uyusmazlik => "Uyuşmazlık var",
        KontrolSonucu.KontrolEdilemedi => "Kontrol edilemedi",
        _ => throw new ArgumentOutOfRangeException(nameof(sonuc)),
    };

    public static string DersDurumuAdi(YazOkuluDersDurumu durum) => durum switch
    {
        YazOkuluDersDurumu.BasarisizDers => "Başarısız ders",
        YazOkuluDersDurumu.NotYukseltme => "Not yükseltme",
        YazOkuluDersDurumu.DahaOnceAlinmamis => "Daha önce alınmamış ders",
        _ => throw new ArgumentOutOfRangeException(nameof(durum)),
    };

    public static string GorusAdi(YazOkuluGorusu gorus) => gorus switch
    {
        YazOkuluGorusu.Uygun => "Uygun",
        YazOkuluGorusu.UygunDegil => "Uygun değil",
        _ => throw new ArgumentOutOfRangeException(nameof(gorus)),
    };

    public static string Tarih(DateOnly tarih) => tarih.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
