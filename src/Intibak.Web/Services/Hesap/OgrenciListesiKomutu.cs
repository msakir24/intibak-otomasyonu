using System.Text;

namespace Intibak.Web.Services.Hesap;

public static class OgrenciListesiKomutu
{
    public const string Ad = "ogrenci-listesi";

    public static async Task<int> CalistirAsync(IServiceProvider services, string[] args)
    {
        if (args is not [_, "--onizle" or "--uygula"])
        {
            Console.Error.WriteLine("Kullanım: ogrenci-listesi <UTF-8 CSV> --onizle | --uygula");
            return 2;
        }

        using var kapsam = services.CreateScope();
        var servis = kapsam.ServiceProvider.GetRequiredService<OgrenciListesiServisi>();
        var uygula = args[1] == "--uygula";
        try
        {
            using var okuyucu = new StreamReader(args[0], new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false);
            var (sonuc, hatalar) = await servis.AktarAsync(okuyucu, uygula);
            if (sonuc is null)
            {
                foreach (var hata in hatalar) Console.Error.WriteLine(hata);
                return 1;
            }

            Console.WriteLine(uygula ? "Öğrenci kayıt listesi işlendi." : "Önizleme. Veritabanına yazılmadı.");
            Console.WriteLine($"Eklenen: {sonuc.Eklenen}, güncellenen: {sonuc.Guncellenen}, çıkarılan: {sonuc.Cikarilan}, toplam: {sonuc.Toplam}");
            return 0;
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            Console.Error.WriteLine("CSV dosyası okunamadı. Dosya yolunu, erişim iznini ve UTF-8 kodlamasını kontrol edin.");
            return 1;
        }
    }
}
