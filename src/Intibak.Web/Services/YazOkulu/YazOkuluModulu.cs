using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>
/// Yaz okulu modülünün anahtarı: <c>YazOkulu:Etkin</c>, varsayılan kapalı. Tabloları oluşturan migration uygulanmadan
/// açılmamalıdır. Kapalıyken servisler veritabanı bağlamını alamaz; modülden hiçbir sorgu gitmez.
/// </summary>
public sealed class YazOkuluModulu(IConfiguration yapilandirma)
{
    public const string EtkinlikAnahtari = "YazOkulu:Etkin";
    public const string KapaliIletisi = "Yaz okulu modülü kapalı.";

    /// <summary>Eksik veya geçersiz değerde modül kapalı kalır.</summary>
    public bool Etkin { get; } = bool.TryParse(yapilandirma[EtkinlikAnahtari], out var etkin) && etkin;

    /// <summary>
    /// Bölümün kendi programının ÖSYM kodu (<c>YazOkulu:BolumProgramKodu:Yks</c> / <c>:Dgs</c>). Resmî kod henüz
    /// bilinmiyor (Karar Y-2); tanımsızsa öğrencinin taban puanı boş kalır ve kontrol "kontrol edilemedi" olur.
    /// </summary>
    public string? BolumProgramKodu(OsymSinavi sinav) =>
        yapilandirma[$"YazOkulu:BolumProgramKodu:{sinav}"]?.Trim() is { Length: > 0 } kod ? kod : null;

    /// <summary>Servislerin bağlamı aldığı tek yer; modül kapalıysa servis kurulamaz.</summary>
    internal IntibakDbContext Baglam(IntibakDbContext db) => Etkin ? db : throw new InvalidOperationException(KapaliIletisi);
}

/// <summary>
/// Yaz okulu controller'larına konur. Modül kapalıyken 404 döner; kaynak süzgeci controller'dan (ve servislerinden) önce çalışır.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class YazOkuluEtkinAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!context.HttpContext.RequestServices.GetRequiredService<YazOkuluModulu>().Etkin) context.Result = new NotFoundResult();
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}

public static class YazOkuluKaydi
{
    public static IServiceCollection AddYazOkulu(this IServiceCollection services) => services
        .AddSingleton<YazOkuluModulu>()
        .AddSingleton(YazOkuluKuralAyarlari.Varsayilan)
        .AddScoped<ISonucPostasi, SmtpSonucPostasi>()
        .AddScoped<OsymTabanPuanServisi>()
        .AddScoped<YazOkuluBasvuruServisi>()
        .AddScoped<YazOkuluBelgeServisi>()
        .AddScoped<YazOkuluGorusServisi>()
        .AddScoped<YazOkuluDonemServisi>()
        .AddScoped<YazOkuluSonucListesiServisi>()
        .AddScoped<DersYazOkuluDurumuServisi>()
        .AddScoped<IYazOkuluVerisi, EfYazOkuluVerisi>();
}
