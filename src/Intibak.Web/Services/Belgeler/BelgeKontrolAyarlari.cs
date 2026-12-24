using Microsoft.Extensions.Configuration;

namespace Intibak.Web.Services.Belgeler;

public static class BelgeKontrolAyarlari
{
    public const string EtkinlikAnahtari = "BelgeKontrolu:Etkin";

    /// <summary>Eksik veya geçersiz yapılandırmada otomatik kontrol kapalı kalır.</summary>
    public static bool EtkinMi(IConfiguration yapilandirma) =>
        bool.TryParse(yapilandirma[EtkinlikAnahtari], out var etkin) && etkin;

    /// <summary>Gerçek kontrol sağlayıcısı yokken yapılandırma tek başına otomatik kontrolü açamaz.</summary>
    public static bool EtkinMi(IConfiguration yapilandirma, IBelgeKontrolu kontrol) =>
        kontrol is not KapaliBelgeKontrolu && EtkinMi(yapilandirma);
}
