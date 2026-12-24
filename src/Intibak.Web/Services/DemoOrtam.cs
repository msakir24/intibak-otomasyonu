using System.Net;

namespace Intibak.Web.Services;

internal static class DemoOrtam
{
    public const string Ad = "Demo";
    public const int Port = 5159;
    public const string Adres = "http://127.0.0.1:5159";
    public const string Baglanti = @"Server=(localdb)\IntibakDemo;Database=IntibakOtomasyonu_Demo;Integrated Security=True;TrustServerCertificate=True";

    public static bool IstekYerelMi(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)
        && context.Request.Host.Host == "127.0.0.1" && context.Request.Host.Port == Port;
}
