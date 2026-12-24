using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Web.Services;

/// <summary>
/// Bölüm yönetiminin açıkça çağırdığı, tek işlemli müfredat etkinleştirme komutu.
/// Önce denetim raporu yazdırır; ancak kimlik ve ProgramAkts verilirse değişiklik yapar.
/// İş kuralı ve denetim kaydı <see cref="IMufredatEtkinlestirmeServisi"/>'ndedir (bölüm paneliyle ortaktır);
/// komut satırı aktörü <see cref="DenetimAktoru.Konsol"/> ile kaydedilir.
/// </summary>
public static class MufredatAktiflestirmeKomutu
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static async Task<int> CalistirAsync(
        IServiceProvider services,
        int mufredatId,
        decimal programAkts,
        TextWriter? cikti = null,
        CancellationToken iptal = default)
    {
        cikti ??= Console.Out;
        await using var kapsam = services.CreateAsyncScope();
        var sp = kapsam.ServiceProvider;
        // DI kaydı varsa o kullanılır; yoksa (ör. kayıt eklenmeden) aynı sınıf bağımlılıklarıyla oluşturulur.
        var servis = sp.GetService<IMufredatEtkinlestirmeServisi>()
            ?? ActivatorUtilities.CreateInstance<MufredatEtkinlestirmeServisi>(sp);

        var onizleme = await servis.OnizleAsync(mufredatId, programAkts, iptal);
        var taslakRapor = onizleme.Rapor;

        if (taslakRapor is null)
        {
            await cikti.WriteLineAsync($"Müfredat kimliği {mufredatId} bulunamadı. Hiçbir değişiklik yapılmadı.");
            return 1;
        }

        await cikti.WriteLineAsync(
            $"Denetim: #{taslakRapor.MufredatId} \"{taslakRapor.Ad}\"; {taslakRapor.Ders} ders; " +
            $"tutarlılık {(taslakRapor.Tutarli ? "geçti" : "BAŞARISIZ")}; mevcut geçerlilik {(taslakRapor.Gecerli ? "geçerli" : "geçersiz")}; " +
            $"istenen program AKTS {programAkts.ToString("0.##", Tr)}.");

        var sonuc = await servis.EtkinlestirAsync(mufredatId, programAkts, DenetimAktoru.Konsol(), iptal);
        switch (sonuc.Durum)
        {
            case MufredatEtkinlestirmeDurumu.Etkinlestirildi:
                await cikti.WriteLineAsync(
                    $"Etkinleştirildi: #{sonuc.MufredatId} \"{sonuc.Ad}\", program AKTS {sonuc.ProgramAkts.ToString("0.##", Tr)}. " +
                    (sonuc.OncekiGecerliIdler.Count > 0
                        ? $"Önceki geçerli müfredat pasifleştirildi (#{string.Join(", #", sonuc.OncekiGecerliIdler)})."
                        : ""));
                return 0;

            case MufredatEtkinlestirmeDurumu.DenetimSirasindaSilindi:
                await cikti.WriteLineAsync("Müfredat denetim sırasında silinmiş. Hiçbir değişiklik yapılmadı.");
                return 1;

            case MufredatEtkinlestirmeDurumu.DenetimSirasindaDegisti:
                foreach (var eksik in sonuc.Eksikler)
                    await cikti.WriteLineAsync($"[HATA] {eksik}");
                await cikti.WriteLineAsync("Müfredat denetim sırasında değişti. Hiçbir değişiklik yapılmadı.");
                return 1;

            default:
                foreach (var eksik in sonuc.Eksikler)
                    await cikti.WriteLineAsync($"[HATA] {eksik}");
                await cikti.WriteLineAsync("Hiçbir değişiklik yapılmadı.");
                return 1;
        }
    }
}
