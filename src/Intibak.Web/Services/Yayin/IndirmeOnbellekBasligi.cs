namespace Intibak.Web.Services.Yayin;

/// <summary>
/// Belge ve rapor indirmelerinin (PDF, Excel, CSV; "attachment" olarak verilenler) tarayıcı veya vekil önbelleğine
/// girmemesi için <c>Cache-Control: no-store</c> yazar (AŞ8). Kişisel veri içerirler. Denetleyicilerdeki
/// <c>[ResponseCache(NoStore = true)]</c> asıl önlemdir; bu ara katman, özniteliği unutulan veya başka bir alandaki
/// (ör. öğrenci alanı) indirme uçları için ikinci güvencedir. Yanıt başlıkları gönderilirken çalışır; halihazırda
/// <c>no-store</c> içeren başlığa dokunmaz.
/// </summary>
public static class IndirmeOnbellekBasligi
{
    private static readonly string[] IndirmeTurleri =
    [
        "application/pdf",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "text/csv",
    ];

    public static IApplicationBuilder UseIndirmeOnbellegiKapali(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(static durum =>
            {
                var yanit = (HttpResponse)durum;
                if (IndirmeMi(yanit) && !yanit.Headers.CacheControl.ToString().Contains("no-store", StringComparison.OrdinalIgnoreCase))
                {
                    yanit.Headers.CacheControl = "no-store";
                    yanit.Headers.Pragma = "no-cache";
                }
                return Task.CompletedTask;
            }, context.Response);
            return next(context);
        });

    internal static bool IndirmeMi(HttpResponse yanit)
    {
        if (yanit.Headers.ContentDisposition.ToString().StartsWith("attachment", StringComparison.OrdinalIgnoreCase)) return true;

        var tur = yanit.ContentType;
        return tur is not null && IndirmeTurleri.Any(t => tur.StartsWith(t, StringComparison.OrdinalIgnoreCase));
    }
}
