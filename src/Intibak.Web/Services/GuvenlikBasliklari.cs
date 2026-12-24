using System.Security.Cryptography;

namespace Intibak.Web.Services;

/// <summary>
/// Her yanıta tarayıcı güvenlik başlıklarını ekler. Denetleyicilerin kendi verdiği başlıklar (ör. hassas sayfalarda
/// <c>Referrer-Policy: no-referrer</c>) sonradan yazıldığı için bunların üzerine geçer.
/// </summary>
public static class GuvenlikBasliklari
{
    /// <summary>Satır içi betiğin <c>nonce</c> değerini taşıyan <see cref="HttpContext.Items"/> anahtarı.</summary>
    public const string NonceAnahtari = "csp-nonce";

    /// <summary>
    /// Betikler yalnızca kendi sunucumuzdan ve istek başına üretilen nonce'lu satır içi betikten yüklenir.
    /// Stil kaynağında <c>'unsafe-inline'</c> vardır: arayüzde SVG ve satır içi stil nitelikleri kullanılıyor ve
    /// stil enjeksiyonu betik çalıştırmaz. Dış kaynak (CDN, yazı tipi sunucusu) yoktur.
    /// </summary>
    public static string PolitikaOlustur(string nonce) =>
        "default-src 'self'; " +
        $"script-src 'self' 'nonce-{nonce}'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; " +
        "font-src 'self'; " +
        "connect-src 'self'; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'";

    public static IApplicationBuilder UseGuvenlikBasliklari(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            context.Items[NonceAnahtari] = nonce;

            var basliklar = context.Response.Headers;
            basliklar["Content-Security-Policy"] = PolitikaOlustur(nonce);
            basliklar["X-Content-Type-Options"] = "nosniff";
            basliklar["X-Frame-Options"] = "DENY";
            basliklar["Referrer-Policy"] = "strict-origin-when-cross-origin";
            basliklar["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            return next(context);
        });
}
