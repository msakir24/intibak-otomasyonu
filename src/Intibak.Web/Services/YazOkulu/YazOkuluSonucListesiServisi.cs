using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.YazOkulu;

public enum ListeBicimi { Pdf, Csv }

public sealed record ListeDosyasi(byte[] Icerik, string IcerikTuru, string DosyaAdi);

/// <summary>
/// Yayınlanmış dönemin sonuç listeleri (Yönerge Md. 20). Liste saklanmaz, her istekte kayıtlardan üretilir ve indirme
/// işlem kaydına yazılır. Maskesiz liste kişisel veri içerir; yetki çağıran uç noktada denetlenir.
/// </summary>
public sealed class YazOkuluSonucListesiServisi(IntibakDbContext db, YazOkuluModulu modul, IDenetimKaydi denetim)
{
    private readonly IntibakDbContext _db = modul.Baglam(db);

    public async Task<(ListeDosyasi? Dosya, string? Hata)> IndirAsync(int donemId, bool maskeli, ListeBicimi bicim, DenetimAktoru aktor,
        CancellationToken iptal = default)
    {
        var donem = await _db.YazOkuluDonemleri.AsNoTracking().SingleOrDefaultAsync(d => d.Id == donemId, iptal);
        if (donem is null) return (null, "Dönem bulunamadı.");
        if (donem.SonucYayinlanmaZamani is null) return (null, "Liste, sonuçlar yayınlandıktan sonra oluşturulabilir.");

        var liste = SonucListesi.Olustur(donem.Yil, await KayitSorgusu(_db, donemId).ToListAsync(iptal), maskeli);
        var dosya = Dosya(donem.Yil, liste, bicim);
        await denetim.YazAsync(IslemTuru.YazOkuluListesiIndirildi, aktor, new { donem.Yil, maskeli, bicim = bicim.ToString(), satirSayisi = liste.Satirlar.Count });
        return (dosya, null);
    }

    public static ListeDosyasi Dosya(short yil, SonucListesi liste, ListeBicimi bicim)
    {
        var ad = $"yaz-okulu-{yil}-{(liste.Maskeli ? "maskeli" : "ogrenci-isleri")}";
        return bicim == ListeBicimi.Pdf
            ? new ListeDosyasi(liste.Pdf(), "application/pdf", ad + ".pdf")
            : new ListeDosyasi(liste.Csv(), "text/csv; charset=utf-8", ad + ".csv");
    }

    public static IQueryable<SonucKaydi> KayitSorgusu(IntibakDbContext db, int donemId) =>
        db.YazOkuluDersKartlari.AsNoTracking()
            .Where(k => k.Basvuru.YazOkuluDonemiId == donemId && k.Basvuru.Durum == YazOkuluBasvuruDurumu.GorusTamamlandi && k.Gorus != null)
            .Select(k => new SonucKaydi(k.Basvuru.Ogrenci.UserName!, k.Basvuru.Ogrenci.AdSoyad, k.DersKodu, k.DersAdi, k.KarsiUniversite,
                k.KarsiDersKodu, k.KarsiDersAdi, k.Gorus!.Value));
}
