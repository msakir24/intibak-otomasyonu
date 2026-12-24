using System.Net;
using System.Net.Mail;
using System.Text;
using Intibak.Web.Domain;
using Intibak.Web.Services.Hesap;
using Microsoft.Extensions.Options;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>Yaz okulu sonuç e-postalarının gönderimi; testlerde bellekteki bir uygulamayla değiştirilir.</summary>
public interface ISonucPostasi
{
    bool Hazir { get; }

    Task GonderAsync(string alici, string konu, string metin, CancellationToken iptal = default);
}

/// <summary>Hesap e-postalarıyla aynı SMTP ayarını (<c>Hesap:Smtp</c>) kullanır.</summary>
public sealed class SmtpSonucPostasi(IOptions<HesapPostaAyarlari> secenekler) : ISonucPostasi
{
    private readonly HesapPostaAyarlari _ayar = secenekler.Value;

    public bool Hazir => new SmtpHesapPostasi(secenekler).Hazir;

    public async Task GonderAsync(string alici, string konu, string metin, CancellationToken iptal = default)
    {
        using var istemci = new SmtpClient(_ayar.Sunucu!, _ayar.Port) { EnableSsl = true };
        if (!string.IsNullOrWhiteSpace(_ayar.KullaniciAdi))
            istemci.Credentials = new NetworkCredential(_ayar.KullaniciAdi, _ayar.Parola);
        using var ileti = new MailMessage(_ayar.Gonderen!, alici, konu, metin);
        using var sure = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        sure.CancelAfter(TimeSpan.FromSeconds(20));
        await istemci.SendMailAsync(ileti, sure.Token);
    }
}

public sealed record SonucPostaSatiri(string DersKodu, string DersAdi, string KarsiUniversite, string KarsiDersAdi, YazOkuluGorusu Gorus, string? Gerekce);

public static class SonucEpostasi
{
    public static string Konu(short yil) => $"{yil} yaz okulu ön değerlendirme sonucunuz";

    /// <summary>Yalnızca bu öğrencinin kendi dersleri (Y20.2). "Kesin" veya "onaylandı" ifadesi kullanılmaz (Y21.1).</summary>
    public static string Metin(short yil, string adSoyad, IReadOnlyList<SonucPostaSatiri> dersler)
    {
        var m = new StringBuilder();
        m.Append($"Sayın {adSoyad},\n\n{yil} yaz okulu başvurunuzdaki derslerin ön değerlendirme sonucu:\n");
        foreach (var d in dersler)
        {
            m.Append($"\n{d.DersKodu} {d.DersAdi} – {d.KarsiUniversite}, {d.KarsiDersAdi}\nGörüş: {YazOkuluMetinleri.GorusAdi(d.Gorus)}\n");
            if (!string.IsNullOrWhiteSpace(d.Gerekce)) m.Append($"Gerekçe: {d.Gerekce}\n");
        }
        m.Append($"\n{YazOkuluMetinleri.OnDegerlendirmeNotu}\n{YazOkuluMetinleri.CcBilgisi}\n");
        return m.ToString();
    }
}
