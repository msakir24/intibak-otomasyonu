using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

/// <summary>Doğrulanmış ders bilgileri (biçim kuralları controller'da <see cref="DersKurallari"/> ile uygulanır).</summary>
public sealed record DersBilgisi(string Kod, string Ad, decimal Kredi, decimal? Akts, HarfNotu HarfNotu, bool YabanciDil, int? IcerikBelgeId,
    byte? HaftalikSaat);

/// <summary>
/// Transkript derslerinin eklenmesi, güncellenmesi ve silinmesi. Kayda erişim yetkisi controller'da denetlenir; burada
/// yalnızca durum kuralları ve başvuru içi bütünlük (içerik belgesi aynı başvurunun ders içeriği belgesi olmalı) uygulanır.
/// </summary>
public class DersServisi(IntibakDbContext db, TimeProvider zaman)
{
    private static readonly BelgeTuru[] IcerikTurleri = [BelgeTuru.DersIcerigi, BelgeTuru.OnayliTurkceIcerik];

    public Task<List<TranskriptDersi>> ListeleAsync(int basvuruId) =>
        db.TranskriptDersleri.AsNoTracking()
            .Where(d => d.BasvuruId == basvuruId)
            .OrderBy(d => d.Sira)
            .ToListAsync();

    /// <summary>Başvuruya ait ders; başka başvurunun dersi bu başvuru kimliğiyle bulunamaz.</summary>
    public Task<TranskriptDersi?> GetirAsync(int basvuruId, int dersId) =>
        db.TranskriptDersleri.SingleOrDefaultAsync(d => d.Id == dersId && d.BasvuruId == basvuruId);

    /// <summary>Başvurunun içerik belgesi olarak seçilebilecek belgeleri (ders içeriği, onaylı Türkçe içerik).</summary>
    public Task<List<Belge>> IcerikBelgeleriAsync(int basvuruId) =>
        db.Belgeler.AsNoTracking()
            .Where(b => b.BasvuruId == basvuruId && IcerikTurleri.Contains(b.Tur))
            .OrderBy(b => b.YuklenmeZamani)
            .ToListAsync();

    /// <summary>Kaydeder; kabul edilmezse kullanıcıya gösterilecek nedeni döner.</summary>
    public async Task<string?> EkleAsync(MuafiyetBasvurusu basvuru, DersBilgisi bilgi)
    {
        if (await OnKosulHatasiAsync(basvuru, bilgi) is { } hata) return hata;
        if (await db.TranskriptDersleri.CountAsync(d => d.BasvuruId == basvuru.Id) >= DersKurallari.EnFazlaDersSayisi)
        {
            return $"Bir başvuruya en fazla {DersKurallari.EnFazlaDersSayisi} ders girilebilir.";
        }

        var sira = (await db.TranskriptDersleri.Where(d => d.BasvuruId == basvuru.Id).MaxAsync(d => (int?)d.Sira) ?? 0) + 1;
        var ders = new TranskriptDersi { BasvuruId = basvuru.Id, Kod = bilgi.Kod, Ad = bilgi.Ad, Sira = sira };
        Uygula(ders, bilgi);
        db.TranskriptDersleri.Add(ders);
        basvuru.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> GuncelleAsync(MuafiyetBasvurusu basvuru, TranskriptDersi ders, DersBilgisi bilgi)
    {
        if (ders.BasvuruId != basvuru.Id) throw new InvalidOperationException("Ders bu başvuruya ait değil.");
        if (await OnKosulHatasiAsync(basvuru, bilgi) is { } hata) return hata;

        Uygula(ders, bilgi);
        basvuru.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
        return null;
    }

    public async Task SilAsync(MuafiyetBasvurusu basvuru, TranskriptDersi ders)
    {
        if (ders.BasvuruId != basvuru.Id) throw new InvalidOperationException("Ders bu başvuruya ait değil.");
        if (!BasvuruKurallari.DegistirilebilirMi(basvuru.Durum)) throw new InvalidOperationException("Gönderilmiş başvurunun dersi silinemez.");

        db.TranskriptDersleri.Remove(ders);
        basvuru.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
    }

    private async Task<string?> OnKosulHatasiAsync(MuafiyetBasvurusu basvuru, DersBilgisi bilgi)
    {
        if (!BasvuruKurallari.DegistirilebilirMi(basvuru.Durum)) return "Gönderilmiş başvurunun dersleri değiştirilemez.";
        if (!Enum.IsDefined(bilgi.HarfNotu)) return "Harf notunu listeden seçin.";
        if (!DersKurallari.AktsVeyaSaatVar(bilgi.Akts, bilgi.HaftalikSaat)) return DersKurallari.SaatGerekliHatasi;
        if (bilgi.HaftalikSaat is 0) return "Haftalık ders saati en az 1 olmalı.";
        // İçerik belgesi yalnızca bu başvurunun ders içeriği belgelerinden seçilebilir (başka başvurunun belgesine bağlanamaz).
        if (bilgi.IcerikBelgeId is { } belgeId
            && !await db.Belgeler.AnyAsync(b => b.Id == belgeId && b.BasvuruId == basvuru.Id && IcerikTurleri.Contains(b.Tur)))
        {
            return "İçerik belgesini listeden seçin.";
        }
        return null;
    }

    private static void Uygula(TranskriptDersi ders, DersBilgisi bilgi)
    {
        ders.Kod = bilgi.Kod;
        ders.Ad = bilgi.Ad;
        ders.Kredi = bilgi.Kredi;
        ders.Akts = bilgi.Akts;
        ders.HaftalikSaat = bilgi.HaftalikSaat;
        ders.HarfNotu = bilgi.HarfNotu;
        ders.YabanciDil = bilgi.YabanciDil;
        ders.IcerikBelgeId = bilgi.IcerikBelgeId;
    }
}
