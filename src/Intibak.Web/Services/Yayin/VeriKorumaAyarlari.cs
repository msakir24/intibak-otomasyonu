using Microsoft.AspNetCore.DataProtection;

namespace Intibak.Web.Services.Yayin;

/// <summary>
/// Data Protection anahtarlarının kalıcı saklanması (AŞ8). Oturum çerezi, anti-forgery belirteci, şifre yenileme ve
/// öğrenci kayıt bağlantıları bu anahtarlara bağlıdır; anahtarlar uygulama yeniden başlayınca kaybolursa hepsi geçersiz olur.
/// <code>
/// "DataProtection": { "AnahtarKlasoru": "D:\\IntibakVeri\\DataProtection" }
/// </code>
/// Karar: klasör verilmişse her ortamda kullanılır; verilmemişse Development/Demo/Testing'de çerçevenin varsayılan
/// davranışı korunur (yerel geliştirme için yeterli). Production'da klasör <b>zorunludur</b>: yoksa uygulama
/// <see cref="UretimOnKosullari"/> ile anlaşılır bir hatayla açılmaz. Uyarıyla yetinmek, hatayı ilk yeniden başlatmaya
/// (tüm oturumların ve bekleyen bağlantıların sessizce geçersizleşmesine) ertelerdi.
/// Klasör yalnızca uygulama hesabının okuyup yazabildiği, yedeğe dahil bir konum olmalıdır; anahtarlar şifrelenmeden
/// XML olarak yazılır (erişim izinleriyle korunur).
/// </summary>
public static class VeriKorumaAyarlari
{
    public const string AnahtarKlasoruAnahtari = "DataProtection:AnahtarKlasoru";

    /// <summary>Anahtarlar bu ad altında yalıtılır; dağıtım klasörü değişse de aynı anahtarlar okunur.</summary>
    public const string UygulamaAdi = "Intibak.Otomasyonu";

    /// <summary>Yapılandırılmış anahtar klasörü; tanımsız veya boşsa <c>null</c>.</summary>
    public static string? AnahtarKlasoru(IConfiguration yapilandirma)
    {
        var klasor = yapilandirma[AnahtarKlasoruAnahtari]?.Trim();
        return string.IsNullOrEmpty(klasor) ? null : klasor;
    }

    public static IServiceCollection AddIntibakVeriKoruma(this IServiceCollection servisler, IConfiguration yapilandirma)
    {
        var klasor = AnahtarKlasoru(yapilandirma);
        if (klasor is null) return servisler;

        // Bağıl yol çalışma dizinine göre değişir; anahtarlar farklı yerlere yazılıp kaybolabilir.
        if (!Path.IsPathFullyQualified(klasor))
            throw new InvalidOperationException($"{AnahtarKlasoruAnahtari} tam (mutlak) bir klasör yolu olmalı.");

        servisler.AddDataProtection()
            .SetApplicationName(UygulamaAdi)
            .PersistKeysToFileSystem(new DirectoryInfo(klasor));
        return servisler;
    }
}
