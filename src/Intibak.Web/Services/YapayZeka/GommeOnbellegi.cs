using System.Security.Cryptography;
using System.Text;

namespace Intibak.Web.Services.YapayZeka;

/// <summary>
/// Bölüm derslerinin gömmeleri: bellekte, yol verilmişse diskte de tutulur; uygulama yeniden başlayınca müfredat baştan
/// hesaplanmaz. Dosyada yalnızca metin özeti (SHA-256) ve vektör vardır, metin yoktur. Değişen dersin özeti değiştiği için
/// yalnızca o ders yeniden hesaplanır. Dosya okunamaz veya yazılamazsa uygulama bellekle çalışmaya devam eder.
/// Aynı anda tek iş parçacığından kullanılır (çağıran servis sıraya koyar).
/// </summary>
public sealed class GommeOnbellegi(string? dosya, ILogger? gunluk = null)
{
    private const int Imza = 0x31424749; // "IGB1"
    private const int EnFazlaBoyut = 8192;

    private Dictionary<string, float[]>? _gommeler;
    private bool _degisti;

    public float[]? GetirVeyaHesapla(string metin, Func<string, float[]?> hesapla)
    {
        _gommeler ??= Oku();
        var ozet = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(metin)));
        if (_gommeler.TryGetValue(ozet, out var vektor)) return vektor;
        vektor = hesapla(metin);
        if (vektor is null) return null;
        _gommeler[ozet] = vektor;
        _degisti = true;
        return vektor;
    }

    /// <summary>Yeni hesap varsa dosyayı yeniler. Yarım dosya kalmasın diye önce yanına yazılır, sonra yer değiştirilir.</summary>
    public void Kaydet()
    {
        if (!_degisti || dosya is null || _gommeler is null) return;
        _degisti = false;
        var gecici = $"{dosya}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var yazici = new BinaryWriter(File.Create(gecici)))
            {
                yazici.Write(Imza);
                yazici.Write(_gommeler.Count);
                yazici.Write(_gommeler.Values.First().Length);
                foreach (var (ozet, vektor) in _gommeler)
                {
                    yazici.Write(Convert.FromHexString(ozet));
                    foreach (var sayi in vektor) yazici.Write(sayi);
                }
            }
            File.Move(gecici, dosya, overwrite: true);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            gunluk?.LogWarning("Müfredat gömmeleri diske yazılamadı ({HataTuru}); yeniden başlatınca baştan hesaplanır.", hata.GetType().Name);
            try { File.Delete(gecici); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private Dictionary<string, float[]> Oku()
    {
        if (dosya is null || !File.Exists(dosya)) return [];
        try
        {
            using var okuyucu = new BinaryReader(File.OpenRead(dosya));
            if (okuyucu.ReadInt32() != Imza) throw new InvalidDataException();
            var adet = okuyucu.ReadInt32();
            var boyut = okuyucu.ReadInt32();
            if (adet < 0 || boyut is < 1 or > EnFazlaBoyut
                || okuyucu.BaseStream.Length != 12 + adet * (32L + boyut * 4L)) throw new InvalidDataException();

            var gommeler = new Dictionary<string, float[]>(adet);
            for (var i = 0; i < adet; i++)
            {
                var ozet = Convert.ToHexString(okuyucu.ReadBytes(32));
                var vektor = new float[boyut];
                for (var d = 0; d < boyut; d++) vektor[d] = okuyucu.ReadSingle();
                gommeler[ozet] = vektor;
            }
            return gommeler;
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            gunluk?.LogWarning("Müfredat gömmeleri dosyası okunamadı ({HataTuru}); baştan hesaplanır.", hata.GetType().Name);
            return [];
        }
    }
}
