using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.MufredatAktarimi;

public enum KayitDurumu
{
    /// <summary>Dosya doğrulanamadı; veritabanına hiçbir şey yazılmadı.</summary>
    DogrulamaHatasi,

    /// <summary>Doğrulandı; deneme çalıştırmasıydı, yazılmadı.</summary>
    Denendi,

    /// <summary>Aynı adla müfredat zaten var; yazılmadı (mükerrer aktarım).</summary>
    ZatenVar,

    /// <summary>Yeni müfredat tek transaction'da kaydedildi.</summary>
    Kaydedildi,
}

/// <param name="Mufredat">Doğrulanmış içerik (önizleme özeti için); doğrulama hatasında null.</param>
public sealed record KayitSonucu(KayitDurumu Durum, AktarimBildirimleri Bildirimler, int? MufredatId = null, AktarilacakMufredat? Mufredat = null);

/// <summary>Veritabanına erişen kısım; web içe aktarmasının testleri bunun bellek karşılığını kullanır.</summary>
public interface IMufredatKaydedici
{
    /// <summary>Öğretim dili ve havuz türü listeleri (yalnızca okuma).</summary>
    Task<MufredatReferanslari> ReferanslarAsync(CancellationToken iptal = default);

    Task<KayitSonucu> AktarAsync(AktarimDosyasi dosya, bool deneme, CancellationToken iptal = default, DenetimAktoru? aktor = null);
}

/// <summary>
/// Müfredat dosyasını doğrular ve veritabanına kaydeder (Aşama B4). Kurallar (proje notları §10):
/// <list type="bullet">
/// <item>Tek bir doğrulama hatası varsa hiçbir şey yazılmaz.</item>
/// <item>Her aktarım yeni ve geçersiz bir müfredat oluşturur; mevcut müfredat, ders ve başvurular değiştirilmez
/// (yalnızca ekleme yapılır, hiçbir kayıt güncellenmez ya da silinmez).</item>
/// <item>Aynı adla müfredat varsa hiçbir şey yazılmaz (yeniden çalıştırmak mükerrer kayıt oluşturmaz).</item>
/// <item>Kayıt tek transaction'dadır; herhangi bir hata hepsini geri alır, kısmi müfredat kalmaz.</item>
/// </list>
/// Öğretim dili ve havuz türü listeleri veritabanından okunur; bilinmeyen değer oluşturulmaz.
/// </summary>
public class MufredatKaydedici(IntibakDbContext db, TimeProvider zaman, IDenetimKaydi denetim) : IMufredatKaydedici
{
    public async Task<MufredatReferanslari> ReferanslarAsync(CancellationToken iptal = default) => new(
        await db.OgretimDilleri.AsNoTracking().OrderBy(o => o.Id).Select(o => new ListeSecenegi<int>(o.Ad, o.Id)).ToListAsync(iptal),
        await db.HavuzTurleri.AsNoTracking().OrderBy(h => h.Id).Select(h => new ListeSecenegi<int>(h.Ad, h.Id)).ToListAsync(iptal));

    /// <summary>Yapı ve satır doğrulaması; veritabanına erişmez. Tek bir hata varsa null döner.</summary>
    public static AktarilacakMufredat? Dogrula(AktarimDosyasi dosya, MufredatReferanslari referanslar, AktarimBildirimleri bildirimler) =>
        YapiDogrulayici.Dogrula(dosya, bildirimler) is { } yapi ? SatirDogrulayici.Dogrula(yapi, referanslar, bildirimler) : null;

    public async Task<KayitSonucu> AktarAsync(AktarimDosyasi dosya, bool deneme, CancellationToken iptal = default, DenetimAktoru? aktor = null)
    {
        var bildirimler = new AktarimBildirimleri();
        var mufredat = Dogrula(dosya, await ReferanslarAsync(iptal), bildirimler);
        if (mufredat is null) return new KayitSonucu(KayitDurumu.DogrulamaHatasi, bildirimler);

        if (await db.Mufredatlar.AnyAsync(m => m.Ad == mufredat.Ad, iptal))
        {
            return new KayitSonucu(KayitDurumu.ZatenVar, bildirimler, Mufredat: mufredat);
        }
        if (deneme) return new KayitSonucu(KayitDurumu.Denendi, bildirimler, Mufredat: mufredat);

        var varlik = MufredatEslestirici.Varliklar(mufredat, zaman.GetUtcNow().UtcDateTime);
        await using var islem = await db.Database.BeginTransactionAsync(iptal);
        try
        {
            db.Mufredatlar.Add(varlik);
            await db.SaveChangesAsync(iptal);
            if (aktor is not null)
                await denetim.YazAsync(IslemTuru.MufredatIceAktarildi, aktor, new { mufredatId = varlik.Id, dersSayisi = mufredat.Dersler.Count });
            await islem.CommitAsync(iptal);
            return new KayitSonucu(KayitDurumu.Kaydedildi, bildirimler, varlik.Id, mufredat);
        }
        catch (DbUpdateException hata) when (hata.InnerException is SqlException { Number: 2601 or 2627 } sql
                                             && sql.Message.Contains("UX_Mufredatlar_Ad", StringComparison.Ordinal))
        {
            // Aynı adla müfredat bu arada başka bir aktarımla kaydedildi; transaction geri alınır.
            return new KayitSonucu(KayitDurumu.ZatenVar, bildirimler, Mufredat: mufredat);
        }
    }
}
