using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

/// <summary>
/// Profilin okunması ve kaydedilmesi. Her yöntem kullanıcı kimliğini parametre alır; controller bunu yalnızca oturumdan
/// verir, böylece öğrenci başka birinin profiline erişemez (kimlik istekten alınmaz).
/// </summary>
public class OgrenciProfiliServisi(IntibakDbContext db, TimeProvider zaman)
{
    public Task<OgrenciProfili?> GetirAsync(string kullaniciId) =>
        db.Set<OgrenciProfili>().AsNoTracking().SingleOrDefaultAsync(p => p.KullaniciId == kullaniciId);

    /// <summary>Profil, gönderilmiş başvuru yokken düzenlenebilir (kullanıcı kararı, 29.10.2026); taslak engel değildir.</summary>
    public async Task<bool> DuzenlenebilirMiAsync(string kullaniciId) =>
        !await db.MuafiyetBasvurulari.AnyAsync(b => b.OgrenciKullaniciId == kullaniciId && b.Durum != BasvuruDurumu.Taslak);

    /// <summary>Değerler önceden <see cref="OgrenciProfiliKurallari"/> ile doğrulanmış olmalıdır.</summary>
    public async Task KaydetAsync(string kullaniciId, string cepTelefonu, GirisTuru girisTuru, short girisYili, OgretimTuru ogretimTuru)
    {
        if (!await DuzenlenebilirMiAsync(kullaniciId))
        {
            throw new InvalidOperationException("Gönderilmiş başvurusu olan öğrencinin profili değiştirilemez.");
        }

        var profil = await db.Set<OgrenciProfili>().SingleOrDefaultAsync(p => p.KullaniciId == kullaniciId);
        if (profil is null)
        {
            profil = new OgrenciProfili { KullaniciId = kullaniciId, CepTelefonu = cepTelefonu };
            db.Add(profil);
        }

        profil.CepTelefonu = cepTelefonu;
        profil.GirisTuru = girisTuru;
        profil.GirisYili = girisYili;
        profil.OgretimTuru = ogretimTuru;
        profil.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
    }
}
