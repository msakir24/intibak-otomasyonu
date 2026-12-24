namespace Intibak.Web.Services;

/// <summary>
/// "Bugün" ve görüntülenen tarihler sunucunun saat dilimine değil Türkiye saatine (UTC+3) göre hesaplanır.
/// Veritabanında zamanlar UTC saklanır; gün sınırı, dönem ataması, süre takibi ve ekrandaki tarihler hep bu sınıftan geçer.
/// </summary>
public static class TurkiyeZamani
{
    public static TimeZoneInfo Dilimi { get; } = TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");

    /// <summary>UTC saklanan bir zamanı Türkiye saatine çevirir. <c>Unspecified</c> (EF'in döndürdüğü) değer UTC sayılır.</summary>
    public static DateTime Yerel(DateTime utc)
    {
        var belirli = utc.Kind switch
        {
            DateTimeKind.Local => utc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(utc, DateTimeKind.Utc),
        };
        return TimeZoneInfo.ConvertTimeFromUtc(belirli, Dilimi);
    }

    /// <summary>UTC saklanan bir zamanın Türkiye'deki takvim günü.</summary>
    public static DateOnly Gun(DateTime utc) => DateOnly.FromDateTime(Yerel(utc));

    /// <summary>Ekranda ve dışa aktarımlarda kullanılan <c>dd.MM.yyyy</c> biçimi.</summary>
    public static string Tarih(DateTime utc) => Yerel(utc).ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// <see cref="TimeProvider.GetLocalNow"/> sunucunun makine saatine değil Türkiye saatine göre çalışsın diye.
/// Uygulama boyunca tek <see cref="TimeProvider"/> olarak kaydedilir.
/// </summary>
public sealed class TurkiyeSaatiSaglayici : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => TurkiyeZamani.Dilimi;
}
