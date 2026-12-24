using System.Security.Cryptography;

namespace Intibak.Web.Services.Belgeler;

/// <summary>Belge dosyalarının saklandığı yer. Testlerde bellekte çalışan bir uygulamayla değiştirilebilir.</summary>
public interface IBelgeDeposu
{
    /// <summary>İçeriği yeni, rastgele adlı bir dosyaya yazar; adı, boyutu ve SHA-256 özetini döner.</summary>
    Task<(string DepoAdi, long Boyut, string Sha256)> KaydetAsync(Stream icerik, CancellationToken iptal = default);

    Stream Ac(string depoAdi);

    /// <summary>Dosyayı siler; dosya zaten yoksa hata vermez.</summary>
    void Sil(string depoAdi);
}

public sealed class BelgeDeposuSecenekleri
{
    /// <summary>
    /// Dosyaların klasörü. Boşsa yerel uygulama verisi klasörü (%LOCALAPPDATA%\IntibakOtomasyonu\Belgeler) kullanılır:
    /// web kökü dışındadır ve proje klasörü gibi bulutla eşitlenmez (belgeler kişisel veridir).
    /// </summary>
    public string? Klasor { get; set; }
}

/// <summary>
/// Diskte, web kökü dışında saklama. Dosya adı kullanıcı girdisinden değil rastgele üretilir (yol geçişi ve ad çakışması
/// olmaz). Dosya yalnızca yetki denetiminden geçen bir controller eylemiyle okunur.
/// </summary>
public sealed class DiskBelgeDeposu : IBelgeDeposu
{
    private readonly string _klasor;

    public DiskBelgeDeposu(Microsoft.Extensions.Options.IOptions<BelgeDeposuSecenekleri> secenekler)
    {
        _klasor = string.IsNullOrWhiteSpace(secenekler.Value.Klasor)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IntibakOtomasyonu", "Belgeler")
            : Path.GetFullPath(secenekler.Value.Klasor);
        Directory.CreateDirectory(_klasor);
    }

    public async Task<(string DepoAdi, long Boyut, string Sha256)> KaydetAsync(Stream icerik, CancellationToken iptal = default)
    {
        var depoAdi = $"{Guid.NewGuid():N}.pdf";
        var yol = Yol(depoAdi);
        try
        {
            await using var dosya = new FileStream(yol, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            using var ozet = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var tampon = new byte[81920];
            long boyut = 0;
            int okunan;
            while ((okunan = await icerik.ReadAsync(tampon, iptal)) > 0)
            {
                ozet.AppendData(tampon, 0, okunan);
                await dosya.WriteAsync(tampon.AsMemory(0, okunan), iptal);
                boyut += okunan;
            }
            return (depoAdi, boyut, Convert.ToHexStringLower(ozet.GetHashAndReset()));
        }
        catch
        {
            File.Delete(yol);
            throw;
        }
    }

    public Stream Ac(string depoAdi) =>
        new FileStream(Yol(depoAdi), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);

    public void Sil(string depoAdi) => File.Delete(Yol(depoAdi));

    // Depo adı yalnızca bu sınıfın ürettiği biçimde olabilir; başka bir değer klasör dışına çıkamaz.
    private string Yol(string depoAdi)
    {
        if (depoAdi.Length != 36 || !depoAdi.EndsWith(".pdf", StringComparison.Ordinal)
            || !depoAdi.AsSpan(0, 32).ContainsOnlyHex())
        {
            throw new ArgumentException("Geçersiz depo adı.", nameof(depoAdi));
        }
        return Path.Combine(_klasor, depoAdi);
    }
}

file static class OnaltilikDenetim
{
    public static bool ContainsOnlyHex(this ReadOnlySpan<char> s)
    {
        foreach (var c in s)
        {
            if (!char.IsAsciiHexDigitLower(c)) return false;
        }
        return true;
    }
}
