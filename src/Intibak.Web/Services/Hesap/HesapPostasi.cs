using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.WebUtilities;

namespace Intibak.Web.Services.Hesap;

public sealed class HesapPostaAyarlari
{
    public string? Sunucu { get; set; }
    public int Port { get; set; } = 587;
    public string? Gonderen { get; set; }
    public string? KullaniciAdi { get; set; }
    public string? Parola { get; set; }
}

public enum HesapPostaTuru { OgrenciKaydi, ParolaYenileme }

public interface IHesapPostasi
{
    bool Hazir { get; }
    Task GonderAsync(string alici, Uri baglanti, HesapPostaTuru tur);
}

public sealed class SmtpHesapPostasi(IOptions<HesapPostaAyarlari> secenekler) : IHesapPostasi
{
    private readonly HesapPostaAyarlari _ayar = secenekler.Value;

    public bool Hazir => !string.IsNullOrWhiteSpace(_ayar.Sunucu)
        && _ayar.Port is > 0 and <= 65535
        && OgrenciListesiCsv.EpostaNormalestir(_ayar.Gonderen) is not null
        && (string.IsNullOrWhiteSpace(_ayar.KullaniciAdi) == string.IsNullOrEmpty(_ayar.Parola));

    public async Task GonderAsync(string alici, Uri baglanti, HesapPostaTuru tur)
    {
        using var istemci = new SmtpClient(_ayar.Sunucu!, _ayar.Port) { EnableSsl = true };
        if (!string.IsNullOrWhiteSpace(_ayar.KullaniciAdi))
            istemci.Credentials = new NetworkCredential(_ayar.KullaniciAdi, _ayar.Parola);

        using var ileti = new MailMessage(_ayar.Gonderen!, alici)
        {
            Subject = tur == HesapPostaTuru.OgrenciKaydi
                ? "İntibak Otomasyonu öğrenci hesabı doğrulaması" : "İntibak Otomasyonu parola yenileme",
            Body = $"İşlemi tamamlamak için bir saat içinde bu bağlantıyı kullanın.\n\n{baglanti.AbsoluteUri}\n\nBu isteği siz göndermediyseniz iletiyi yok sayabilirsiniz.",
        };
        using var sure = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await istemci.SendMailAsync(ileti, sure.Token);
    }
}

internal static class HesapBaglantisi
{
    public static Uri? Kok(string? adres, IWebHostEnvironment ortam)
    {
        if (ortam.IsEnvironment(DemoOrtam.Ad)) return new Uri(DemoOrtam.Adres + "/");

        return Uri.TryCreate(adres, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0
            ? new Uri(uri.AbsoluteUri.TrimEnd('/') + "/") : null;
    }

    public static Uri Olustur(Uri kok, string yol, Dictionary<string, string?> degerler) =>
        new(QueryHelpers.AddQueryString(new Uri(kok, yol).AbsoluteUri, degerler));
}
