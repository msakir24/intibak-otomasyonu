using System.Reflection;
using Intibak.Web.Areas.Bolum.Controllers;
using Intibak.Web.Services.Yayin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Net.Http.Headers;

namespace Intibak.Tests.Yayin;

/// <summary>PDF/Excel/CSV indirmelerinin önbelleğe girmemesi (AŞ8). Veritabanına gitmez.</summary>
public class IndirmeOnbellekTestleri
{
    private static async Task<HttpResponseMessage> GetirAsync(string yol)
    {
        using var host = await new HostBuilder()
            .ConfigureWebHost(w => w
                .UseTestServer()
                .Configure(app =>
                {
                    app.UseIndirmeOnbellegiKapali();
                    app.Run(context => context.Request.Path.Value switch
                    {
                        "/indirme" => Yanit(context, "application/pdf", "attachment; filename=belge.pdf"),
                        "/excel" => Yanit(context, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", null),
                        "/csv" => Yanit(context, "text/csv; charset=utf-8", null),
                        "/pdf-satir-ici" => Yanit(context, "application/pdf", null),
                        "/zip-ek" => Yanit(context, "application/zip", "attachment; filename=a.zip"),
                        "/zaten" => Yanit(context, "application/pdf", "attachment; filename=b.pdf", "no-store,no-cache"),
                        "/herkese-acik" => Yanit(context, "application/pdf", "attachment; filename=c.pdf", "public, max-age=600"),
                        _ => Yanit(context, "text/html", null, "public, max-age=60"),
                    });
                }))
            .StartAsync(TestContext.Current.CancellationToken);
        using var istemci = host.GetTestClient();
        return await istemci.GetAsync(yol, TestContext.Current.CancellationToken);
    }

    private static Task Yanit(HttpContext context, string tur, string? ek, string? onbellek = null)
    {
        context.Response.ContentType = tur;
        if (ek is not null) context.Response.Headers.ContentDisposition = ek;
        if (onbellek is not null) context.Response.Headers.CacheControl = onbellek;
        return context.Response.WriteAsync("x");
    }

    [Theory]
    [InlineData("/indirme")]
    [InlineData("/excel")]
    [InlineData("/csv")]
    [InlineData("/pdf-satir-ici")]
    [InlineData("/zip-ek")] // yalnızca içerik türüne değil, "attachment" olmasına da bakılır
    [InlineData("/herkese-acik")] // açıkça herkese açık verilmiş olsa bile indirme önbelleğe girmez
    public async Task IndirmeYanitlarindaNoStoreVardir(string yol)
    {
        using var yanit = await GetirAsync(yol);

        Assert.True(yanit.Headers.CacheControl?.NoStore, $"{yol}: Cache-Control no-store içermeli.");
        Assert.False(yanit.Headers.CacheControl!.Public);
        Assert.Contains("no-cache", yanit.Headers.Pragma.ToString());
    }

    [Fact]
    public async Task ZatenNoStoreOlanBaslikDegistirilmez()
    {
        using var yanit = await GetirAsync("/zaten");

        // İstemci tarafı ayrıştırma ayırıcıyı ", " biçimine getirebilir; içerik aynı kalmalı.
        Assert.Equal("no-store,no-cache", yanit.Headers.GetValues("Cache-Control").Single().Replace(", ", ","));
        Assert.False(yanit.Headers.Contains("Pragma")); // yeniden yazılmadı
    }

    [Fact]
    public async Task IndirmeOlmayanYanitlaraDokunmaz()
    {
        using var yanit = await GetirAsync("/baska");

        Assert.Equal("public, max-age=60", yanit.Headers.GetValues("Cache-Control").Single());
    }

    // Bölüm alanındaki dosya indiren eylemlerin hepsi denetleyici düzeyinde de NoStore ister (ara katmana ek olarak).
    [Theory]
    [InlineData(typeof(BasvurularController), nameof(BasvurularController.Belge))]
    [InlineData(typeof(BasvurularController), nameof(BasvurularController.Csv))]
    [InlineData(typeof(BasvurularController), nameof(BasvurularController.Excel))]
    [InlineData(typeof(BasvurularController), nameof(BasvurularController.KararPdf))]
    [InlineData(typeof(BasvurularController), nameof(BasvurularController.KararExcel))]
    [InlineData(typeof(YazilarController), nameof(YazilarController.Pdf))]
    [InlineData(typeof(MufredatAktarimiController), nameof(MufredatAktarimiController.Sablon))]
    public void BolumIndirmeEylemleriNoStoreIster(Type denetleyici, string eylem)
    {
        var metot = denetleyici.GetMethod(eylem, BindingFlags.Public | BindingFlags.Instance)!;
        var oznitelik = metot.GetCustomAttribute<ResponseCacheAttribute>() ?? denetleyici.GetCustomAttribute<ResponseCacheAttribute>();

        Assert.NotNull(oznitelik);
        Assert.True(oznitelik.NoStore);
        Assert.Equal(ResponseCacheLocation.None, oznitelik.Location);
    }
}
