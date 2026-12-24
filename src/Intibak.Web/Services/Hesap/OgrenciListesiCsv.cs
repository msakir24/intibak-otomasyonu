using System.Net.Mail;
using Microsoft.VisualBasic.FileIO;

namespace Intibak.Web.Services.Hesap;

public sealed record OgrenciListeSatiri(string OgrenciNo, string AdSoyad, string Eposta);

public static class OgrenciListesiCsv
{
    public static (IReadOnlyList<OgrenciListeSatiri> Satirlar, IReadOnlyList<string> Hatalar)
        Oku(TextReader okuyucu, string alanAdi)
    {
        alanAdi = alanAdi.Trim();
        if (okuyucu.Peek() == '\uFEFF')
            okuyucu.Read();
        using var csv = new TextFieldParser(okuyucu) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = true };
        csv.SetDelimiters(";");
        try
        {
            if (csv.ReadFields() is not ["OgrenciNo", "AdSoyad", "Eposta"])
                return ([], ["Başlık OgrenciNo;AdSoyad;Eposta olmalıdır."]);
        }
        catch (MalformedLineException)
        {
            return ([], [$"Satır {csv.ErrorLineNumber}: başlık okunamadı."]);
        }

        var satirlar = new List<OgrenciListeSatiri>();
        var hatalar = new List<string>();
        var numaralar = new HashSet<string>(StringComparer.Ordinal);
        var adresler = new HashSet<string>(StringComparer.Ordinal);
        while (!csv.EndOfData)
        {
            var sira = csv.LineNumber;
            string[]? hucreler;
            try { hucreler = csv.ReadFields(); }
            catch (MalformedLineException)
            {
                hatalar.Add($"Satır {csv.ErrorLineNumber}: CSV biçimi geçersiz.");
                continue;
            }

            if (hucreler is not [var numara, var ad, var eposta])
            {
                hatalar.Add($"Satır {sira}: üç sütun bekleniyor.");
                continue;
            }

            var oncekiHataSayisi = hatalar.Count;
            if (numara.Length is < 5 or > 12 || !numara.All(char.IsAsciiDigit))
                hatalar.Add($"Satır {sira}: öğrenci numarası 5–12 rakam olmalıdır.");
            if (ad.Length is < 1 or > 150 || ad.Any(char.IsControl))
                hatalar.Add($"Satır {sira}: ad soyad 1–150 karakter olmalıdır ve kontrol karakteri içeremez.");
            var adres = EpostaNormalestir(eposta);
            if (adres is null || !string.Equals(adres[(adres.LastIndexOf('@') + 1)..], alanAdi, StringComparison.OrdinalIgnoreCase))
                hatalar.Add($"Satır {sira}: e-posta yapılandırılmış kurum alanına ait olmalıdır.");
            if (!numaralar.Add(numara))
                hatalar.Add($"Satır {sira}: öğrenci numarası birden fazla kez yazılmış.");
            if (adres is not null && !adresler.Add(adres))
                hatalar.Add($"Satır {sira}: e-posta birden fazla kez yazılmış.");

            if (hatalar.Count == oncekiHataSayisi)
                satirlar.Add(new(numara, ad, adres!));
        }

        if (satirlar.Count == 0 && hatalar.Count == 0)
            hatalar.Add("Öğrenci listesi boş.");
        return hatalar.Count == 0 ? (satirlar, []) : ([], hatalar);
    }

    public static string? EpostaNormalestir(string? eposta)
    {
        var adres = eposta?.Trim();
        if (string.IsNullOrEmpty(adres) || adres.Length > 254 || adres.Any(char.IsWhiteSpace)
            || adres.Count(c => c == '@') != 1 || !MailAddress.TryCreate(adres, out var posta)
            || !string.Equals(adres, posta.Address, StringComparison.Ordinal))
            return null;

        return adres.ToLowerInvariant();
    }
}
