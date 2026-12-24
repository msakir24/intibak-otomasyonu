using System.Text.Json;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Ciktilar;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

public sealed class BelgeAyarlariServisi(IntibakDbContext db, IDenetimKaydi denetim)
{
    public static Task<BelgeAyari?> KaydiOkuAsync(IntibakDbContext db, CancellationToken ct) =>
        db.BelgeAyarlari.AsNoTracking().SingleOrDefaultAsync(a => a.Id == BelgeAyari.TekilId, ct);

    public static BelgeAyarlariIcerigi IcerigiOku(BelgeAyari? ayar) => ayar is null
        ? BelgeAyarlariIcerigi.Varsayilan
        : JsonSerializer.Deserialize<BelgeAyarlariIcerigi>(ayar.Icerik)!;

    public async Task<bool> KaydetAsync(BelgeAyarlariIcerigi icerik, string? surum, DenetimAktoru aktor, CancellationToken ct)
    {
        var ayar = await db.BelgeAyarlari.SingleOrDefaultAsync(a => a.Id == BelgeAyari.TekilId, ct);
        if ((ayar is null ? null : Convert.ToHexString(ayar.Surum)) != surum)
            return false;

        var onceki = IcerigiOku(ayar);
        if (ayar is null)
        {
            ayar = new BelgeAyari { Icerik = JsonSerializer.Serialize(icerik) };
            db.BelgeAyarlari.Add(ayar);
        }
        else
        {
            ayar.Icerik = JsonSerializer.Serialize(icerik);
            // Aynı içerikle kaydetme de sürüm kontrolünden geçer.
            db.Entry(ayar).Property(a => a.Icerik).IsModified = true;
        }

        try
        {
            // Denetim kaydı ve ayar aynı DbContext üzerinden tek SaveChanges ile yazılır.
            await denetim.YazAsync(IslemTuru.BelgeAyarlariDegistirildi, aktor, new
            {
                uyeSayisi = icerik.Uyeler.Count,
                uyelerDegisti = !onceki.Uyeler.SequenceEqual(icerik.Uyeler),
                sablonDegisti = onceki.Sablon != icerik.Sablon,
            });
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 }) { return false; }
    }
}
