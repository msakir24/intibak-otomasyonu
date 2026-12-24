using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// <c>mufredat-icerik-aktar &lt;müfredat klasörü&gt; [--deneme | --geri-alma-denemesi]</c> yönetim komutu (Program.cs).
/// Müfredat adı klasördeki <c>Müfredat.csv</c>'den, içerikler <c>Icerik/</c> alt klasöründeki tek CSV dosyasından okunur.
/// Sonuç veritabanından okunarak raporlanır. Çıkış kodu: 0 başarılı, 1 doğrulama/plan hatası, 2 dosya okunamadı.
/// </summary>
public static class IcerikAktarimKomutu
{
    public const string IcerikKlasoru = "Icerik";

    public static async Task<int> CalistirAsync(IServiceProvider services, string klasor, IcerikAktarimModu mod, TextWriter? cikti = null)
    {
        cikti ??= Console.Out;
        string mufredatAdi;
        AktarimSayfasi icerikDosyasi;
        try
        {
            var mufredatSayfasi = CsvOkuyucu.KlasorOku(klasor).Sayfalar
                .Single(s => TurkceKarsilastirma.AdEsit(s.Ad, MufredatSablonu.MufredatSayfasi));
            mufredatAdi = mufredatSayfasi.Satirlar
                .First(r => TurkceKarsilastirma.AdEsit(r.Hucre(0).Metin, MufredatSablonu.MufredatAdiAlani)).Hucre(1).Metin!.Trim();
            icerikDosyasi = CsvOkuyucu.KlasorOku(Path.Combine(klasor, IcerikKlasoru)).Sayfalar.Single();
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
        {
            await cikti.WriteLineAsync($"Dosyalar okunamadı: {hata.Message}");
            return 2;
        }

        using var kapsam = services.CreateScope();
        var sonuc = await kapsam.ServiceProvider.GetRequiredService<IcerikKaydedici>().AktarAsync(mufredatAdi, icerikDosyasi, mod);

        foreach (var b in sonuc.Bildirimler.Tumu)
        {
            var yer = string.Join(" / ", new[] { b.Sayfa, b.Satir?.ToString(), b.Sutun }.Where(x => !string.IsNullOrEmpty(x)));
            await cikti.WriteLineAsync($"[{(b.Duzey == BildirimDuzeyi.Hata ? "HATA" : "UYARI")}] {yer}: {b.Mesaj}");
        }
        if (!sonuc.Basarili)
        {
            await cikti.WriteLineAsync($"İçerik aktarılmadı{(sonuc.GeriAlindi ? " (transaction geri alındı)" : "")}. Veritabanında hiçbir değişiklik yok.");
            return 1;
        }

        await cikti.WriteLineAsync(mod switch
        {
            IcerikAktarimModu.Deneme => $"Deneme: {sonuc.Yazilan} ders güncellenecek, {sonuc.Ayni} ders zaten aynı. Veritabanına yazılmadı.",
            IcerikAktarimModu.GeriAlmaDenemesi => $"Geri alma denemesi: {sonuc.Yazilan} ders transaction içinde yazıldı ve veritabanı kısıtlarından geçti; " +
                                                  "transaction geri alındı, hiçbir değişiklik kalmadı.",
            _ => sonuc.Yazilan == 0
                ? $"Bütün içerikler zaten aynı ({sonuc.Ayni} ders). Hiçbir şey yazılmadı."
                : $"Kaydedildi: {sonuc.Yazilan} dersin içeriği yazıldı; {sonuc.Ayni} ders zaten aynıydı.",
        });

        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var mufredatId = await db.Mufredatlar.Where(m => m.Ad == mufredatAdi).Select(m => m.Id).SingleAsync();
        var durumlar = await db.Dersler.Where(d => d.MufredatId == mufredatId)
            .GroupBy(d => d.IcerikDurumu).Select(g => new { g.Key, Sayi = g.Count() }).ToListAsync();
        var kaynakli = await db.Dersler.CountAsync(d => d.MufredatId == mufredatId && d.IcerikKaynagi != null && d.IcerikKaynakAdi != null);
        var fark = await db.DersKaynakFarklari.CountAsync(f => f.Ders.MufredatId == mufredatId);
        int S(IcerikDurumu d) => durumlar.SingleOrDefault(x => x.Key == d)?.Sayi ?? 0;

        await cikti.WriteLineAsync($"Denetim (veritabanından): mevcut {S(IcerikDurumu.Mevcut)}, eksik {S(IcerikDurumu.Eksik)}, " +
                                   $"bulunamadı {S(IcerikDurumu.Yok)}, alınmadı {S(IcerikDurumu.Alinmadi)}; kaynak adı ve adresi olan {kaynakli}; kaynak farkı {fark}");
        return 0;
    }
}
