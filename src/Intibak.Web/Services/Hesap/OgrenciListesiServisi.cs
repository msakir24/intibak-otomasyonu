using System.Data;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.Hesap;

public sealed record OgrenciListesiSonucu(int Eklenen, int Guncellenen, int Cikarilan, int Toplam)
{
    public bool DegisiklikVar => Eklenen + Guncellenen + Cikarilan > 0;
}

public sealed class OgrenciListesiServisi(IntibakDbContext db, IDenetimKaydi denetim, IConfiguration ayarlar)
{
    public async Task<KaydaUygunOgrenci?> EpostaIleBulAsync(string? eposta, CancellationToken iptal = default)
    {
        var normal = OgrenciListesiCsv.EpostaNormalestir(eposta);
        if (normal is null || !AlandanMi(normal, ayarlar["Hesap:OgrenciEpostaAlanAdi"])) return null;

        return await db.KaydaUygunOgrenciler.AsNoTracking().SingleOrDefaultAsync(o => o.Eposta == normal, iptal);
    }

    public async Task<(OgrenciListesiSonucu? Sonuc, IReadOnlyList<string> Hatalar)> AktarAsync(TextReader okuyucu, bool uygula)
    {
        var alan = ayarlar["Hesap:OgrenciEpostaAlanAdi"]?.Trim();
        if (string.IsNullOrEmpty(alan) || Uri.CheckHostName(alan) != UriHostNameType.Dns || !alan.Contains('.'))
            return (null, ["Hesap:OgrenciEpostaAlanAdi için kurumun onayladığı e-posta alan adını yapılandırın."]);

        var (satirlar, hatalar) = OgrenciListesiCsv.Oku(okuyucu, alan);
        if (hatalar.Count > 0) return (null, hatalar);

        if (!uygula) return (await FarkAsync(satirlar), []);

        await using var islem = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var sonuc = await FarkAsync(satirlar);
        if (sonuc.DegisiklikVar)
        {
            // Liste kurumsal anlık görüntüdür. Tek işlem kullanmak adres değişimlerinde benzersiz indeksi korur.
            await db.KaydaUygunOgrenciler.ExecuteDeleteAsync();
            db.KaydaUygunOgrenciler.AddRange(satirlar.Select(s => new KaydaUygunOgrenci
            {
                OgrenciNo = s.OgrenciNo,
                AdSoyad = s.AdSoyad,
                Eposta = s.Eposta,
            }));
            await denetim.YazAsync(IslemTuru.OgrenciListesiGuncellendi, DenetimAktoru.Konsol(), sonuc);
        }
        await islem.CommitAsync();
        return (sonuc, []);
    }

    private async Task<OgrenciListesiSonucu> FarkAsync(IReadOnlyList<OgrenciListeSatiri> satirlar)
    {
        var mevcut = await db.KaydaUygunOgrenciler.AsNoTracking().ToDictionaryAsync(o => o.OgrenciNo);
        var yeni = satirlar.ToDictionary(s => s.OgrenciNo, StringComparer.Ordinal);
        var eklenen = yeni.Keys.Count(no => !mevcut.ContainsKey(no));
        var cikarilan = mevcut.Keys.Count(no => !yeni.ContainsKey(no));
        var guncellenen = satirlar.Count(s => mevcut.TryGetValue(s.OgrenciNo, out var o)
            && (o.AdSoyad != s.AdSoyad || o.Eposta != s.Eposta));
        return new OgrenciListesiSonucu(eklenen, guncellenen, cikarilan, satirlar.Count);
    }

    private static bool AlandanMi(string adres, string? alan) =>
        !string.IsNullOrWhiteSpace(alan) && adres.EndsWith("@" + alan.Trim(), StringComparison.OrdinalIgnoreCase);
}
