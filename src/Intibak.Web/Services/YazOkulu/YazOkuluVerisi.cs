using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>Kartta seçilebilecek bölüm dersi.</summary>
public sealed record YazDersSecenegi(int Id, string Kod, string Ad, byte? Yariyil);

public sealed record GecerliMufredat(int Id, string Ad);

/// <summary>
/// Yaz okulu ekranlarının okuma sorguları tek yerde (muafiyet panelindeki <c>IBasvuruPaneliVerisi</c> deseni): sayfalar
/// testte veritabanı olmadan sentetik veriyle açılabilir. Yazma işlemleri doğrudan servislerdedir. Kayda erişim yetkisi
/// controller'da denetlenir.
/// </summary>
public interface IYazOkuluVerisi
{
    // ---- Öğrenci ----
    Task<YazOkuluDonemi?> AcikDonemAsync(CancellationToken iptal = default);
    Task<IReadOnlyList<YazOkuluBasvurusu>> OgrencininBasvurulariAsync(string kullaniciId, CancellationToken iptal = default);

    /// <summary>Değiştirme işlemlerine verilebilecek (izlenen) kayıt.</summary>
    Task<YazOkuluBasvurusu?> BasvuruAsync(int id, CancellationToken iptal = default);
    Task<BasvuruKontrolleri?> OnKontrollerAsync(int basvuruId, CancellationToken iptal = default);
    Task<IReadOnlyList<string>> EksiklerAsync(YazOkuluBasvurusu b, CancellationToken iptal = default);
    Task<bool> ProfilVarMiAsync(string kullaniciId, CancellationToken iptal = default);
    Task<IReadOnlyList<YazDersSecenegi>> DerslerAsync(int mufredatId, CancellationToken iptal = default);
    Task<IReadOnlyDictionary<int, string>> OgretimDilleriAsync(CancellationToken iptal = default);
    Task<IReadOnlyList<OsymProgramSecenegi>> ProgramAraAsync(YazOkuluBasvurusu b, string? arama, CancellationToken iptal = default);
    Task<OsymProgramSecenegi?> ProgramAsync(int programId, CancellationToken iptal = default);
    Task<YazOkuluBelgesi?> BelgeAsync(int basvuruId, int belgeId, CancellationToken iptal = default);

    // ---- Komisyon ----
    Task<IReadOnlyList<YazOkuluDonemOzeti>> DonemlerAsync(CancellationToken iptal = default);
    Task<IReadOnlyList<YazOkuluListeSatiri>> ListeAsync(int donemId, CancellationToken iptal = default);

    /// <summary>Yalnızca gönderilmiş başvuru; taslak personele görünmez.</summary>
    Task<YazOkuluBasvurusu?> GonderilmisAsync(int id, CancellationToken iptal = default);
    Task<IReadOnlyList<OsymTabloOzeti>> OsymTablolariAsync(CancellationToken iptal = default);
    Task<GecerliMufredat?> GecerliMufredatAsync(CancellationToken iptal = default);
    Task<IReadOnlyList<DersYazDurumuSatiri>> DersDurumlariAsync(int mufredatId, short yil, CancellationToken iptal = default);
}

public sealed class EfYazOkuluVerisi(IntibakDbContext db, YazOkuluModulu modul, YazOkuluBasvuruServisi basvurular, YazOkuluBelgeServisi belgeler,
    YazOkuluGorusServisi gorusler, YazOkuluDonemServisi donemler, OsymTabanPuanServisi puanlar, DersYazOkuluDurumuServisi dersDurumlari) : IYazOkuluVerisi
{
    private readonly IntibakDbContext _db = modul.Baglam(db);

    public Task<YazOkuluDonemi?> AcikDonemAsync(CancellationToken iptal = default) => basvurular.AcikDonemAsync(iptal);

    public async Task<IReadOnlyList<YazOkuluBasvurusu>> OgrencininBasvurulariAsync(string kullaniciId, CancellationToken iptal = default) =>
        await basvurular.OgrencininBasvurulariAsync(kullaniciId, iptal);

    public Task<YazOkuluBasvurusu?> BasvuruAsync(int id, CancellationToken iptal = default) => basvurular.GetirAsync(id, iptal);

    public Task<BasvuruKontrolleri?> OnKontrollerAsync(int basvuruId, CancellationToken iptal = default) => basvurular.OnKontrollerAsync(basvuruId, iptal);

    public Task<IReadOnlyList<string>> EksiklerAsync(YazOkuluBasvurusu b, CancellationToken iptal = default) => basvurular.EksiklerAsync(b, iptal);

    public Task<bool> ProfilVarMiAsync(string kullaniciId, CancellationToken iptal = default) =>
        _db.OgrenciProfilleri.AnyAsync(p => p.KullaniciId == kullaniciId, iptal);

    public async Task<IReadOnlyList<YazDersSecenegi>> DerslerAsync(int mufredatId, CancellationToken iptal = default) =>
        await DersSorgusu(_db, mufredatId).ToListAsync(iptal);

    public static IQueryable<YazDersSecenegi> DersSorgusu(IntibakDbContext db, int mufredatId) =>
        db.Dersler.AsNoTracking().Where(d => d.MufredatId == mufredatId).OrderBy(d => d.Yariyil == null).ThenBy(d => d.Yariyil).ThenBy(d => d.Kod)
            .Select(d => new YazDersSecenegi(d.Id, d.Kod, d.Ad, d.Yariyil));

    public async Task<IReadOnlyDictionary<int, string>> OgretimDilleriAsync(CancellationToken iptal = default) =>
        await _db.OgretimDilleri.AsNoTracking().OrderBy(d => d.Id).ToDictionaryAsync(d => d.Id, d => d.Ad, iptal);

    public Task<IReadOnlyList<OsymProgramSecenegi>> ProgramAraAsync(YazOkuluBasvurusu b, string? arama, CancellationToken iptal = default) =>
        basvurular.ProgramAraAsync(b, arama, iptal);

    public Task<OsymProgramSecenegi?> ProgramAsync(int programId, CancellationToken iptal = default) =>
        ProgramSorgusu(_db, programId).SingleOrDefaultAsync(iptal);

    public static IQueryable<OsymProgramSecenegi> ProgramSorgusu(IntibakDbContext db, int programId) =>
        db.OsymProgramPuanlari.AsNoTracking().Where(p => p.Id == programId)
            .Select(p => new OsymProgramSecenegi(p.Id, p.Tablo.Yil, p.ProgramKodu, p.UniversiteAdi, p.BirimAdi, p.ProgramAdi, p.OgretimTuru, p.BursDurumu));

    public Task<YazOkuluBelgesi?> BelgeAsync(int basvuruId, int belgeId, CancellationToken iptal = default) => belgeler.GetirAsync(basvuruId, belgeId, iptal);

    public async Task<IReadOnlyList<YazOkuluDonemOzeti>> DonemlerAsync(CancellationToken iptal = default) => await donemler.ListeleAsync(iptal);

    public async Task<IReadOnlyList<YazOkuluListeSatiri>> ListeAsync(int donemId, CancellationToken iptal = default) => await gorusler.ListeleAsync(donemId, iptal);

    public Task<YazOkuluBasvurusu?> GonderilmisAsync(int id, CancellationToken iptal = default) => gorusler.GetirAsync(id, iptal);

    public async Task<IReadOnlyList<OsymTabloOzeti>> OsymTablolariAsync(CancellationToken iptal = default) => await puanlar.ListeleAsync(iptal);

    public Task<GecerliMufredat?> GecerliMufredatAsync(CancellationToken iptal = default) =>
        _db.Mufredatlar.AsNoTracking().Where(m => m.Gecerli).Select(m => new GecerliMufredat(m.Id, m.Ad)).SingleOrDefaultAsync(iptal);

    public async Task<IReadOnlyList<DersYazDurumuSatiri>> DersDurumlariAsync(int mufredatId, short yil, CancellationToken iptal = default) =>
        await dersDurumlari.ListeleAsync(mufredatId, yil, iptal);
}
