using Intibak.Web.Domain;

namespace Intibak.Web.Services.Belgeler;

/// <summary>
/// Belgenin beklenen türde olup olmadığının otomatik kontrolü (Yönerge Md. 8). Yapay zekâ bu arayüzün arkasındadır ve
/// kapalı başlar (proje notları §3). Sonuç bir öneridir; akademik karar vermez.
/// </summary>
public interface IBelgeKontrolu
{
    Task<(BelgeKontrolDurumu Durum, string? Not)> KontrolEtAsync(BelgeTuru tur, Stream icerik,
        CancellationToken iptal = default, string? sahibi = null);
}

/// <summary>
/// Yapay zekâ kapalıyken kullanılan kontrol: belge "kontrol edilmedi" olarak işaretlenir ve komisyon elle inceler
/// (kullanıcı kararı, 29.10.2026).
/// </summary>
public sealed class KapaliBelgeKontrolu : IBelgeKontrolu
{
    public Task<(BelgeKontrolDurumu Durum, string? Not)> KontrolEtAsync(BelgeTuru tur, Stream icerik,
        CancellationToken iptal = default, string? sahibi = null) =>
        Task.FromResult<(BelgeKontrolDurumu, string?)>((BelgeKontrolDurumu.KontrolEdilmedi, "Otomatik kontrol kapalı; komisyon elle inceler."));
}
