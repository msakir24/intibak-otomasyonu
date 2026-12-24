using System.Data;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

/// <summary>Etkinleştirme öncesi denetim: müfredatın denetim raporu ve etkinleştirmeyi engelleyen nedenler.</summary>
public sealed record MufredatEtkinlestirmeOnizlemesi(MufredatDenetimRaporu? Rapor, IReadOnlyList<string> Eksikler);

public enum MufredatEtkinlestirmeDurumu
{
    Etkinlestirildi,
    Bulunamadi,
    KurallarGecmedi,
    DenetimSirasindaSilindi,
    DenetimSirasindaDegisti,
}

/// <param name="OncekiGecerliIdler">Etkinleştirmeyle pasifleştirilen müfredatlar (yalnızca başarıda dolu).</param>
public sealed record MufredatEtkinlestirmeSonucu(
    MufredatEtkinlestirmeDurumu Durum,
    int MufredatId,
    string? Ad,
    decimal ProgramAkts,
    IReadOnlyList<string> Eksikler,
    IReadOnlyList<int> OncekiGecerliIdler)
{
    public bool Basarili => Durum == MufredatEtkinlestirmeDurumu.Etkinlestirildi;
}

/// <summary>Müfredat etkinleştirme: bölüm paneli ve komut satırı aynı iş kuralını ve aynı denetim kaydını kullanır.</summary>
public interface IMufredatEtkinlestirmeServisi
{
    /// <summary>
    /// Yalnızca okur. <paramref name="programAkts"/> null ise program AKTS kuralları denetlenmez (ekranda yalnızca
    /// müfredattan doğan engeller gösterilirken kullanılır).
    /// </summary>
    Task<MufredatEtkinlestirmeOnizlemesi> OnizleAsync(int mufredatId, decimal? programAkts, CancellationToken iptal = default);

    Task<MufredatEtkinlestirmeSonucu> EtkinlestirAsync(
        int mufredatId, decimal programAkts, DenetimAktoru aktor, CancellationToken iptal = default);
}

/// <summary>
/// Etkinleştirme tek Serializable transaction'dadır: ön inceleme ile yazma arasında müfredat değişmiş olabileceğinden
/// denetim transaction içinde yeniden yapılır. Önceki geçerli müfredatı pasifleştirme, yeni müfredatı geçerli yapma ve
/// denetim kaydı aynı transaction'da yazılır; herhangi biri başarısız olursa hiçbiri kalmaz. Denetim kaydına kişisel veri
/// yazılmaz (yalnızca müfredat kimliği, program AKTS ve önceki geçerli kimlikler).
/// </summary>
public sealed class MufredatEtkinlestirmeServisi(IntibakDbContext db, IDenetimKaydi denetim) : IMufredatEtkinlestirmeServisi
{
    public async Task<MufredatEtkinlestirmeOnizlemesi> OnizleAsync(
        int mufredatId, decimal? programAkts, CancellationToken iptal = default)
    {
        var rapor = await RaporAsync(mufredatId, iptal);
        var eksikler = programAkts is { } akts
            ? MufredatAktiflestirmeKurallari.Eksikler(mufredatId, akts, rapor)
            : MufredatAktiflestirmeKurallari.RaporEksikleri(mufredatId, rapor);
        return new MufredatEtkinlestirmeOnizlemesi(rapor, eksikler);
    }

    public async Task<MufredatEtkinlestirmeSonucu> EtkinlestirAsync(
        int mufredatId, decimal programAkts, DenetimAktoru aktor, CancellationToken iptal = default)
    {
        var onizleme = await OnizleAsync(mufredatId, programAkts, iptal);
        if (onizleme.Rapor is null)
            return Sonuc(MufredatEtkinlestirmeDurumu.Bulunamadi, mufredatId, null, programAkts, onizleme.Eksikler);
        if (onizleme.Eksikler.Count > 0)
            return Sonuc(MufredatEtkinlestirmeDurumu.KurallarGecmedi, mufredatId, onizleme.Rapor.Ad, programAkts, onizleme.Eksikler);

        try
        {
            await using var islem = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, iptal);

            // Ön inceleme ile yazma arasındaki yarışta müfredat değişmiş olabilir; transaction içinde yeniden denetle.
            var guncelAd = await db.Mufredatlar.AsNoTracking()
                .Where(m => m.Id == mufredatId)
                .Select(m => m.Ad)
                .SingleOrDefaultAsync(iptal);
            if (guncelAd is null)
                return Sonuc(MufredatEtkinlestirmeDurumu.DenetimSirasindaSilindi, mufredatId, onizleme.Rapor.Ad, programAkts, []);

            var guncelRapor = await MufredatDenetimi.RaporAsync(db, guncelAd, iptal);
            var eksikler = MufredatAktiflestirmeKurallari.Eksikler(mufredatId, programAkts, guncelRapor);
            if (eksikler.Count > 0)
                return Sonuc(MufredatEtkinlestirmeDurumu.DenetimSirasindaDegisti, mufredatId, guncelAd, programAkts, eksikler);

            var mufredat = await db.Mufredatlar.SingleAsync(m => m.Id == mufredatId, iptal);
            var onceki = await db.Mufredatlar.Where(m => m.Gecerli).ToListAsync(iptal);
            var oncekiIdler = onceki.Select(m => m.Id).Order().ToList();

            // "En fazla bir geçerli müfredat" benzersiz filtreli indekstir; EF tek toplu işte güncellemelerin sırasını
            // garanti etmediğinden önce eskiler pasifleştirilir (aynı transaction içinde), sonra yenisi geçerli yapılır.
            if (onceki.Count > 0)
            {
                foreach (var kayit in onceki)
                    kayit.Gecerli = false;
                await db.SaveChangesAsync(iptal);
            }

            mufredat.ProgramAkts = programAkts;
            mufredat.Gecerli = true;
            // Denetim kaydı, müfredat değişikliğiyle aynı SaveChanges'te yazılır; transaction ikisini birlikte onaylar.
            await denetim.YazAsync(IslemTuru.MufredatEtkinlestirildi, aktor, new
            {
                mufredatId,
                programAkts,
                oncekiGecerliIdler = oncekiIdler,
            });
            await islem.CommitAsync(iptal);

            return new MufredatEtkinlestirmeSonucu(
                MufredatEtkinlestirmeDurumu.Etkinlestirildi, mufredat.Id, mufredat.Ad, programAkts, [], oncekiIdler);
        }
        catch (DbUpdateException) // Aynı anda başka bir etkinleştirme geçerlilik indeksini aldı.
        {
            return Sonuc(MufredatEtkinlestirmeDurumu.DenetimSirasindaDegisti, mufredatId, onizleme.Rapor.Ad, programAkts,
                ["Aynı sırada başka bir müfredat etkinleştirildi."]);
        }
        catch (SqlException e) when (e.Number == 1205) // Serializable transaction çıkmaza düştü; hiçbir şey yazılmadı.
        {
            return Sonuc(MufredatEtkinlestirmeDurumu.DenetimSirasindaDegisti, mufredatId, onizleme.Rapor.Ad, programAkts,
                ["Aynı sırada başka bir işlem müfredat verisini kullanıyordu."]);
        }
    }

    private async Task<MufredatDenetimRaporu?> RaporAsync(int mufredatId, CancellationToken iptal)
    {
        var ad = await db.Mufredatlar.AsNoTracking()
            .Where(m => m.Id == mufredatId)
            .Select(m => m.Ad)
            .SingleOrDefaultAsync(iptal);
        return ad is null ? null : await MufredatDenetimi.RaporAsync(db, ad, iptal);
    }

    private static MufredatEtkinlestirmeSonucu Sonuc(
        MufredatEtkinlestirmeDurumu durum, int id, string? ad, decimal akts, IReadOnlyList<string> eksikler) =>
        new(durum, id, ad, akts, eksikler, []);
}
