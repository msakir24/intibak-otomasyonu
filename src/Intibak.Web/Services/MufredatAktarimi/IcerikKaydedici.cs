using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.MufredatAktarimi;

public enum IcerikAktarimModu
{
    /// <summary>Yalnızca doğrulama ve plan; veritabanına yazılmaz.</summary>
    Deneme,

    /// <summary>Değişiklikler transaction içinde yazılır, veritabanı kısıtlarından geçtiği doğrulanır ve geri alınır.</summary>
    GeriAlmaDenemesi,

    /// <summary>Değişiklikler transaction içinde yazılır ve kaydedilir.</summary>
    Kaydet,
}

public sealed record IcerikAktarimSonucu(
    bool Basarili,
    AktarimBildirimleri Bildirimler,
    int Yazilan = 0,
    int Ayni = 0,
    bool GeriAlindi = false);

/// <summary>
/// İçerik planını veritabanına uygular (Aşama B5.2). Yalnızca içerik alanları güncellenir; ders bilgileri, kaynak farkları,
/// öğrenci ve başvuru kayıtları değişmez. Bütün güncellemeler tek transaction'dadır: yazılan satır sayısı plandakiyle
/// tutmazsa ya da herhangi bir hata olursa hepsi geri alınır.
/// </summary>
public class IcerikKaydedici(IntibakDbContext db)
{
    public async Task<IcerikAktarimSonucu> AktarAsync(string mufredatAdi, AktarimSayfasi dosya, IcerikAktarimModu mod,
        CancellationToken iptal = default)
    {
        var b = new AktarimBildirimleri();
        var mufredat = await db.Mufredatlar.AsNoTracking().SingleOrDefaultAsync(m => m.Ad == mufredatAdi, iptal);
        if (mufredat is null)
        {
            b.HataEkle(dosya.Ad, null, null, $"'{mufredatAdi}' adlı müfredat veritabanında yok.");
            return new IcerikAktarimSonucu(false, b);
        }

        var kayitlar = IcerikAktarimi.Oku(dosya, b);
        if (kayitlar is null) return new IcerikAktarimSonucu(false, b);

        var mevcut = await db.Dersler.AsNoTracking().Where(d => d.MufredatId == mufredat.Id)
            .Select(d => new MevcutDersIcerigi(d.Id, d.Kod, d.IcerikDurumu, d.Icerik, d.IcerikKaynagi, d.IcerikKaynakAdi, d.IcerikAlinmaZamani))
            .ToListAsync(iptal);
        var plan = IcerikAktarimi.PlanHazirla(mevcut, kayitlar, dosya.Ad, b);
        if (plan is null) return new IcerikAktarimSonucu(false, b);
        if (mod == IcerikAktarimModu.Deneme || plan.Yazilacak.Count == 0)
        {
            return new IcerikAktarimSonucu(true, b, plan.Yazilacak.Count, plan.Ayni.Count);
        }

        await using var islem = await db.Database.BeginTransactionAsync(iptal);
        var yazilan = 0;
        foreach (var (dersId, k) in plan.Yazilacak)
        {
            // Yalnızca hâlâ "alınmadı" olan ders güncellenir; plan ile yazım arasında başka biri içerik girdiyse 0 satır döner.
            yazilan += await db.Dersler
                .Where(d => d.Id == dersId && d.MufredatId == mufredat.Id && d.IcerikDurumu == IcerikDurumu.Alinmadi)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.IcerikDurumu, k.Durum)
                    .SetProperty(d => d.Icerik, k.Icerik)
                    .SetProperty(d => d.IcerikKaynagi, k.KaynakAdresi)
                    .SetProperty(d => d.IcerikKaynakAdi, k.KaynakAdi)
                    .SetProperty(d => d.IcerikAlinmaZamani, k.ErisimZamani), iptal);
        }

        if (yazilan != plan.Yazilacak.Count)
        {
            await islem.RollbackAsync(iptal);
            b.HataEkle(dosya.Ad, null, null,
                $"{plan.Yazilacak.Count} ders güncellenecekti, {yazilan} güncellendi (içerik bu arada değişmiş olabilir). Hiçbir değişiklik kaydedilmedi.");
            return new IcerikAktarimSonucu(false, b, GeriAlindi: true);
        }

        if (mod == IcerikAktarimModu.GeriAlmaDenemesi)
        {
            await islem.RollbackAsync(iptal);
            return new IcerikAktarimSonucu(true, b, yazilan, plan.Ayni.Count, GeriAlindi: true);
        }

        await islem.CommitAsync(iptal);
        return new IcerikAktarimSonucu(true, b, yazilan, plan.Ayni.Count);
    }
}
