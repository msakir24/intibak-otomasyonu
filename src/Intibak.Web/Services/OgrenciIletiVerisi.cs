using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

/// <summary>Md. 16 kapsamında öğrenciye gösterilebilen başvuru alındı bildirimi.</summary>
public sealed record BasvuruAlindiIletisi(string BasvuruNo, DateTime? GonderilmeZamani);

/// <summary>Bildirim verisini öğrencinin oturum kimliğiyle alır.</summary>
public delegate Task<BasvuruAlindiIletisi?> OgrenciIletiKaynagi(string kullaniciId, CancellationToken iptal);

public static class OgrenciIletiVerisi
{
    public static IQueryable<BasvuruAlindiIletisi> Sorgu(IQueryable<MuafiyetBasvurusu> basvurular, string? kullaniciId) =>
        basvurular.AsNoTracking()
            .Where(b => !string.IsNullOrEmpty(kullaniciId)
                && b.OgrenciKullaniciId == kullaniciId && b.Durum != BasvuruDurumu.Taslak)
            .Select(b => new BasvuruAlindiIletisi(b.BasvuruNo, b.GonderilmeZamani));

    public static Task<BasvuruAlindiIletisi?> GetirAsync(IntibakDbContext db, string kullaniciId, CancellationToken iptal) =>
        Sorgu(db.MuafiyetBasvurulari, kullaniciId).SingleOrDefaultAsync(iptal);
}
