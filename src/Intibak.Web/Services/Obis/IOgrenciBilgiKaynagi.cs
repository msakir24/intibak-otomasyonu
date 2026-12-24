namespace Intibak.Web.Services.Obis;

/// <summary>
/// Öğrenci bilgi sisteminden (ÖBİS) gelen akademik bilgilerin kaynağı. Uç nokta, protokol ve kimlik bilgisi henüz
/// belirlenmediği için gerçek bir uygulama yoktur; varsayılan <see cref="KapaliOgrenciBilgiKaynagi"/> hiçbir şey çağırmaz.
/// Bu arayüzün arkasına konacak gerçek uygulama, sonucu önbelleğe almalıdır: headbar her öğrenci sayfasında sorar.
/// </summary>
public interface IOgrenciBilgiKaynagi
{
    /// <summary>Öğrencinin GANO'sunu ister. Değer yoksa ya da kaynak kapalıysa bunu <see cref="GanoSonucu.Durum"/> söyler.</summary>
    Task<GanoSonucu> GanoGetirAsync(string ogrenciNo, CancellationToken iptal = default);
}

public enum GanoDurumu
{
    /// <summary>Kaynak yapılandırılmamış (bağlantı bilgisi yok); hiçbir çağrı yapılmadı.</summary>
    KaynakYapilandirilmadi,

    /// <summary>Kaynağa soruldu, bu öğrenci için GANO dönmedi.</summary>
    Yok,

    /// <summary>Kaynak bir GANO değeri döndürdü (değerin geçerliliği gösterimde ayrıca denetlenir).</summary>
    Alindi,
}

/// <summary>
/// GANO sorgusunun sonucu. <paramref name="KaynakAdi"/> değerin geldiği sistemin kısa adıdır (ör. ÖBİS);
/// <paramref name="CekilmeZamaniUtc"/> değerin kaynaktan alındığı an (UTC) — ekranda gösterilirken
/// <see cref="TurkiyeZamani"/> ile çevrilir.
/// </summary>
public sealed record GanoSonucu(GanoDurumu Durum, decimal? Gano, string? KaynakAdi, DateTime? CekilmeZamaniUtc)
{
    public static GanoSonucu KaynakYok { get; } = new(GanoDurumu.KaynakYapilandirilmadi, null, null, null);

    public static GanoSonucu DegerYok(string kaynakAdi, DateTime cekilmeZamaniUtc) =>
        new(GanoDurumu.Yok, null, kaynakAdi, cekilmeZamaniUtc);

    public static GanoSonucu Deger(decimal gano, string kaynakAdi, DateTime cekilmeZamaniUtc) =>
        new(GanoDurumu.Alindi, gano, kaynakAdi, cekilmeZamaniUtc);
}

/// <summary>
/// Varsayılan kaynak: "kaynak yapılandırılmadı" der, ağ çağrısı yapmaz. Gerçek ÖBİS uygulaması hazır olunca
/// <c>Program.cs</c>'te bunun yerine kaydedilir.
/// </summary>
public sealed class KapaliOgrenciBilgiKaynagi : IOgrenciBilgiKaynagi
{
    public static KapaliOgrenciBilgiKaynagi Ornek { get; } = new();

    public Task<GanoSonucu> GanoGetirAsync(string ogrenciNo, CancellationToken iptal = default) =>
        Task.FromResult(GanoSonucu.KaynakYok);
}
