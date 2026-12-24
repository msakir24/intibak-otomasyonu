using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

/// <summary>Bölüm paneli müfredat ekranlarının verisi. Şimdilik yalnızca okuma; yazma işlemleri ayrı ve açık komutlardır.</summary>
public interface IMufredatYonetimiServisi
{
    Task<MufredatListesiViewModel> ListeAsync(CancellationToken iptal = default);

    /// <summary>Seçilen müfredatın ayrıntısı; kimlik yoksa null.</summary>
    Task<MufredatYonetimDetayiViewModel?> AyrintiAsync(int id, CancellationToken iptal = default);
}

/// <summary>
/// Müfredat yönetimi verisi (yalnızca okuma). Sorgular izlemesizdir ve yalnızca ekranda gösterilen alanları okur; ders içerik
/// metni (nvarchar(max)) hiç yüklenmez. Model kurma işi <see cref="MufredatYonetimiGorunumu"/>'ndadır.
/// </summary>
public sealed class MufredatYonetimiServisi(IntibakDbContext db) : IMufredatYonetimiServisi
{
    /// <summary>Müfredat başına ders ve havuz sayısıyla liste sorgusu (sıralama modelde yapılır).</summary>
    public static IQueryable<MufredatListeKaydi> ListeSorgusu(IntibakDbContext db) =>
        db.Mufredatlar.AsNoTracking().Select(m => new MufredatListeKaydi(
            m.Id, m.Ad, m.Gecerli, m.ProgramAkts, m.OlusturulmaZamani, m.Dersler.Count, m.SecmeliHavuzlar.Count));

    /// <summary>Müfredatın kendisi (dersler ve havuzlar ayrı sorgularla gelir).</summary>
    public static IQueryable<Mufredat> MufredatSorgusu(IntibakDbContext db, int id) =>
        db.Mufredatlar.AsNoTracking().Where(m => m.Id == id)
            .Select(m => new Mufredat
            {
                Id = m.Id, Ad = m.Ad, Gecerli = m.Gecerli, ProgramAkts = m.ProgramAkts, OlusturulmaZamani = m.OlusturulmaZamani,
            });

    /// <summary>Dersler, ders içerik metni olmadan.</summary>
    public static IQueryable<Ders> DersSorgusu(IntibakDbContext db, int mufredatId) =>
        db.Dersler.AsNoTracking().Where(d => d.MufredatId == mufredatId)
            .Select(d => new Ders
            {
                Id = d.Id, MufredatId = d.MufredatId, Kod = d.Kod, Ad = d.Ad, Yariyil = d.Yariyil, Kredi = d.Kredi, Akts = d.Akts,
                Tur = d.Tur, OgretimDiliId = d.OgretimDiliId, Sira = d.Sira, TeorikSaat = d.TeorikSaat,
                UygulamaSaat = d.UygulamaSaat, IcerikDurumu = d.IcerikDurumu,
            });

    public static IQueryable<YazOkuluKaydi> YazOkuluSorgusu(IntibakDbContext db, int mufredatId) =>
        db.DersYazOkuluDurumlari.AsNoTracking().Where(y => y.Ders.MufredatId == mufredatId)
            .Select(y => new YazOkuluKaydi(y.Yil, y.Durum));

    public async Task<MufredatListesiViewModel> ListeAsync(CancellationToken iptal = default) =>
        MufredatYonetimiGorunumu.Liste(await ListeSorgusu(db).ToListAsync(iptal));

    public async Task<MufredatYonetimDetayiViewModel?> AyrintiAsync(int id, CancellationToken iptal = default)
    {
        var mufredat = await MufredatSorgusu(db, id).SingleOrDefaultAsync(iptal);
        if (mufredat is null) return null;

        var dersler = await DersSorgusu(db, id).ToListAsync(iptal);
        var havuzlar = await db.SecmeliHavuzlar.AsNoTracking().Where(h => h.MufredatId == id)
            .Include(h => h.SecimKurallari)
            .Include(h => h.HavuzDersleri)
            .ToListAsync(iptal);

        // Havuz bağlantıları, yukarıda yüklenen ders nesnelerine bağlanır; başka müfredatın dersine giden bağlantı
        // (aktarımın üretmediği, ama veritabanının engellemediği bir durum) sessizce atlanır, ekranı bozmaz.
        var kimlikle = dersler.ToDictionary(d => d.Id);
        foreach (var havuz in havuzlar)
        {
            havuz.HavuzDersleri = havuz.HavuzDersleri.Where(b => kimlikle.ContainsKey(b.DersId)).ToList();
            foreach (var baglanti in havuz.HavuzDersleri) baglanti.Ders = kimlikle[baglanti.DersId];
        }

        mufredat.Dersler = dersler;
        mufredat.SecmeliHavuzlar = havuzlar;

        return MufredatYonetimiGorunumu.Ayrinti(
            mufredat,
            await db.OgretimDilleri.AsNoTracking().ToDictionaryAsync(o => o.Id, o => o.Ad, iptal),
            await db.HavuzTurleri.AsNoTracking().ToDictionaryAsync(h => h.Id, h => h.Ad, iptal),
            await YazOkuluSorgusu(db, id).ToListAsync(iptal));
    }
}
