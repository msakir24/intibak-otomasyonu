using Intibak.Web.Data;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// <c>mufredat-aktar</c> yönetim komutu (Program.cs). Klasördeki CSV dosyalarını okur, <see cref="MufredatKaydedici"/> ile
/// doğrulayıp kaydeder ve sonucu veritabanından okuyarak raporlar. Çıkış kodu: 0 kaydedildi / denendi / zaten var,
/// 1 doğrulama hatası veya denetim tutarsızlığı, 2 dosya okunamadı.
/// </summary>
public static class MufredatAktarimKomutu
{
    public static async Task<int> CalistirAsync(IServiceProvider services, string klasor, bool deneme, TextWriter? cikti = null)
    {
        cikti ??= Console.Out;
        AktarimDosyasi dosya;
        try
        {
            dosya = CsvOkuyucu.KlasorOku(klasor);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or FormatException)
        {
            await cikti.WriteLineAsync($"Dosyalar okunamadı: {hata.Message}");
            return 2;
        }

        using var kapsam = services.CreateScope();
        var kaydedici = kapsam.ServiceProvider.GetRequiredService<MufredatKaydedici>();
        var sonuc = await kaydedici.AktarAsync(dosya, deneme);

        foreach (var b in sonuc.Bildirimler.Tumu)
        {
            var yer = string.Join(" / ", new[] { b.Sayfa, b.Satir?.ToString(), b.Sutun }.Where(x => !string.IsNullOrEmpty(x)));
            await cikti.WriteLineAsync($"[{(b.Duzey == BildirimDuzeyi.Hata ? "HATA" : "UYARI")}] {yer}: {b.Mesaj}");
        }

        await cikti.WriteLineAsync(sonuc.Durum switch
        {
            KayitDurumu.DogrulamaHatasi => $"Doğrulama hatası: {sonuc.Bildirimler.Hatalar.Count()} hata. Veritabanına hiçbir şey yazılmadı.",
            KayitDurumu.Denendi => "Deneme: dosyalar hatasız doğrulandı, aynı adla müfredat yok. Veritabanına yazılmadı.",
            KayitDurumu.ZatenVar => "Aynı adla müfredat zaten var. Mükerrer kayıt oluşturulmadı; veritabanına hiçbir şey yazılmadı.",
            _ => $"Kaydedildi: müfredat kimliği {sonuc.MufredatId} (geçerli değil; etkinleştirme ayrı işlemdir).",
        });
        if (sonuc.Durum is KayitDurumu.DogrulamaHatasi) return 1;
        if (sonuc.Durum is KayitDurumu.Denendi) return 0;

        // Kaydedilen (ya da zaten var olan) müfredat, dosyadaki adla veritabanından denetlenir.
        var ad = dosya.Sayfalar.FirstOrDefault(s => TurkceKarsilastirma.AdEsit(s.Ad, MufredatSablonu.MufredatSayfasi))
            ?.Satirlar.FirstOrDefault(r => TurkceKarsilastirma.AdEsit(r.Hucre(0).Metin, MufredatSablonu.MufredatAdiAlani))
            ?.Hucre(1).Metin?.Trim();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var rapor = ad is null ? null : await MufredatDenetimi.RaporAsync(db, ad);
        if (rapor is null)
        {
            await cikti.WriteLineAsync("Denetim: müfredat veritabanında bulunamadı.");
            return 1;
        }

        await cikti.WriteLineAsync($"Denetim (veritabanından): #{rapor.MufredatId} \"{rapor.Ad}\", geçerli: {(rapor.Gecerli ? "evet" : "hayır")}");
        await cikti.WriteLineAsync($"  Ders {rapor.Ders} (zorunlu {rapor.Zorunlu}, ortak zorunlu {rapor.OrtakZorunlu}, seçmeli {rapor.Secmeli}); " +
                                   $"havuz {rapor.Havuz}; seçim kuralı {rapor.SecimKurali}; havuz–ders bağlantısı {rapor.HavuzDersi}; kaynak farkı {rapor.KaynakFarki}");
        await cikti.WriteLineAsync($"  Tekrarlanan kod {rapor.TekrarlananKod}; havuzsuz seçmeli {rapor.HavuzsuzSecmeli}; havuzdaki zorunlu {rapor.HavuzdakiZorunlu}; " +
                                   $"yarıyılı 1–8 dışında {rapor.YariyilAraligiDisinda}; içeriği alınmadı {rapor.IcerikAlinmadi}");
        foreach (var (yariyil, kredi, akts) in rapor.YariyilToplamlari)
        {
            await cikti.WriteLineAsync($"  {yariyil}. yarıyıl: {kredi:0.##} kredi, {akts:0.##} AKTS");
        }
        await cikti.WriteLineAsync($"  Toplam: {rapor.YariyilToplamlari.Sum(t => t.Kredi):0.##} kredi, {rapor.YariyilToplamlari.Sum(t => t.Akts):0.##} AKTS");
        await cikti.WriteLineAsync(rapor.Tutarli ? "Denetim: tutarlı." : "Denetim: TUTARSIZLIK VAR.");
        return rapor.Tutarli ? 0 : 1;
    }
}
