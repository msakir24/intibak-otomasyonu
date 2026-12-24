namespace Intibak.Web.Services.Yayin;

/// <summary>
/// Production ortamında açılıştan önce zorunlu yayın ayarlarını denetler (AŞ8). Eksik veya yer tutucu bir değer
/// "sessizce çalışan ama güvensiz/kararsız" bir kuruluma yol açmasın diye uygulama anlaşılır bir hatayla açılmaz.
/// Development, Demo ve Testing ortamlarında denetim yapılmaz. Hata iletileri gizli değer içermez.
/// </summary>
public static class UretimOnKosullari
{
    /// <summary>Örnek yapılandırma dosyasındaki değerlerin yer tutucu olduğunu gösteren iz (büyük/küçük harf duyarsız).</summary>
    public const string YerTutucuIzi = "yer-tutucu";

    public static IReadOnlyList<string> Denetle(IConfiguration yapilandirma)
    {
        var sorunlar = new List<string>();

        var adlarMetni = yapilandirma["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(adlarMetni))
        {
            sorunlar.Add("AllowedHosts boş; üretimde yalnızca gerçek alan adı veya adları tanımlanmalı.");
        }
        else
        {
            var adlar = adlarMetni.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (adlar.Contains("*"))
                sorunlar.Add("AllowedHosts '*' (her ana bilgisayar adı kabul); üretimde gerçek alan adı veya adları tanımlanmalı.");
            if (adlar.Any(YerTutucuMu))
                sorunlar.Add("AllowedHosts hâlâ yer tutucu bir alan adı içeriyor; gerçek alan adıyla değiştirin.");
        }

        var klasor = VeriKorumaAyarlari.AnahtarKlasoru(yapilandirma);
        if (klasor is null)
            sorunlar.Add($"{VeriKorumaAyarlari.AnahtarKlasoruAnahtari} tanımlı değil; oturum ve bağlantı anahtarları kalıcı bir klasörde saklanmalı.");
        else if (!Path.IsPathFullyQualified(klasor))
            sorunlar.Add($"{VeriKorumaAyarlari.AnahtarKlasoruAnahtari} tam (mutlak) bir klasör yolu olmalı.");
        else if (YerTutucuMu(klasor))
            sorunlar.Add($"{VeriKorumaAyarlari.AnahtarKlasoruAnahtari} hâlâ yer tutucu bir yol içeriyor; gerçek klasörle değiştirin.");

        return sorunlar;
    }

    /// <summary>Ortam Production ise ve sorun varsa açılışı durduran <see cref="InvalidOperationException"/> fırlatır.</summary>
    public static void Zorunlu(IConfiguration yapilandirma, IHostEnvironment ortam)
    {
        if (!ortam.IsProduction()) return;

        var sorunlar = Denetle(yapilandirma);
        if (sorunlar.Count == 0) return;

        throw new InvalidOperationException(
            "Üretim (Production) ortamı yapılandırması eksik veya yer tutucu içeriyor:" +
            string.Concat(sorunlar.Select(s => Environment.NewLine + " - " + s)));
    }

    private static bool YerTutucuMu(string deger) => deger.Contains(YerTutucuIzi, StringComparison.OrdinalIgnoreCase);
}
