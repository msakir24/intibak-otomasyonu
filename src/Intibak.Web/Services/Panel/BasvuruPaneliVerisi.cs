using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.Panel;

/// <summary>Bir dönemde bir durumdaki gönderilmiş başvuru sayısı.</summary>
public sealed record DonemSayimi(int DonemId, short AkademikYil, DonemTuru Tur, BasvuruDurumu Durum, int Sayi);

public sealed record DonemSureKaydi(int DonemId, BasvuruDurumu Durum, DateOnly? YaziTarihi, DateTime? GonderilmeZamani);

/// <summary>Başvuru listesinin bir satırı için gereken alanlar.</summary>
public sealed record ListeKaydi(int Id, string BasvuruNo, string OgrenciNo, string AdSoyad, string? GeldigiUniversite,
    DateTime? GonderilmeZamani, BasvuruDurumu Durum, string? YaziSayisi = null, DateOnly? YaziTarihi = null);

/// <summary>
/// Bölüm panelinin salt okunur veri kaynağı (B6.3). Taslak başvurular hiçbir sorguda yer almaz; tek kayıt erişimi ayrıca
/// controller'da kayıt bazlı yetkiden geçer. Testlerde veritabanısız bir sürümle değiştirilir.
/// </summary>
public interface IBasvuruPaneliVerisi
{
    Task<IReadOnlyList<DonemSayimi>> DonemSayimlariAsync();

    Task<IReadOnlyList<DonemSureKaydi>> DonemSureKayitlariAsync();

    Task<Donem?> DonemAsync(int donemId);

    Task<IReadOnlyList<ListeKaydi>> ListeAsync(int donemId);

    /// <summary>Öğrencisi, dönemi, belgeleri ve transkript dersleriyle birlikte.</summary>
    Task<MuafiyetBasvurusu?> BasvuruAsync(int basvuruId);

    Task<OgrenciProfili?> ProfilAsync(string kullaniciId);

    /// <summary>Başvurusuyla birlikte; başka başvurunun belgesi bu başvuru kimliğiyle bulunamaz.</summary>
    Task<Belge?> BelgeAsync(int basvuruId, int belgeId);
}

public sealed class EfBasvuruPaneliVerisi(IntibakDbContext db) : IBasvuruPaneliVerisi
{
    private IQueryable<MuafiyetBasvurusu> Gonderilmis =>
        db.MuafiyetBasvurulari.AsNoTracking().Where(b => b.Durum != BasvuruDurumu.Taslak);

    public async Task<IReadOnlyList<DonemSayimi>> DonemSayimlariAsync() =>
        await Gonderilmis.Where(b => b.DonemId != null)
            .GroupBy(b => new { DonemId = b.DonemId!.Value, b.Donem!.AkademikYil, b.Donem.Tur, b.Durum })
            .Select(g => new DonemSayimi(g.Key.DonemId, g.Key.AkademikYil, g.Key.Tur, g.Key.Durum, g.Count()))
            .ToListAsync();

    public Task<Donem?> DonemAsync(int donemId) =>
        db.Donemler.AsNoTracking().SingleOrDefaultAsync(d => d.Id == donemId);

    public async Task<IReadOnlyList<DonemSureKaydi>> DonemSureKayitlariAsync() =>
        await Gonderilmis.Where(b => b.DonemId != null && (b.Durum == BasvuruDurumu.Yeni || b.Durum == BasvuruDurumu.Inceleniyor))
            .Select(b => new DonemSureKaydi(b.DonemId!.Value, b.Durum, (DateOnly?)b.GelenYazi!.Tarih, b.GonderilmeZamani))
            .ToListAsync();

    public async Task<IReadOnlyList<ListeKaydi>> ListeAsync(int donemId) =>
        await Gonderilmis.Where(b => b.DonemId == donemId)
            .Select(b => new ListeKaydi(b.Id, b.BasvuruNo, b.Ogrenci.UserName!, b.Ogrenci.AdSoyad, b.GeldigiUniversite,
                b.GonderilmeZamani, b.Durum, b.GelenYazi!.Sayi, (DateOnly?)b.GelenYazi.Tarih))
            .ToListAsync();

    public Task<MuafiyetBasvurusu?> BasvuruAsync(int basvuruId) =>
        Gonderilmis
            .Include(b => b.Ogrenci)
            .Include(b => b.Donem)
            .Include(b => b.GelenYazi)
            .Include(b => b.Belgeler)
            .Include(b => b.TranskriptDersleri)
            .Include(b => b.Mufredat).ThenInclude(m => m!.Dersler)
            .Include(b => b.Eslestirmeler).ThenInclude(e => e.Kaynaklar).ThenInclude(k => k.TranskriptDersi)
            .Include(b => b.Eslestirmeler).ThenInclude(e => e.Hedefler).ThenInclude(h => h.Ders)
            .AsSplitQuery()
            .SingleOrDefaultAsync(b => b.Id == basvuruId);

    public Task<OgrenciProfili?> ProfilAsync(string kullaniciId) =>
        db.OgrenciProfilleri.AsNoTracking().SingleOrDefaultAsync(p => p.KullaniciId == kullaniciId);

    public Task<Belge?> BelgeAsync(int basvuruId, int belgeId) =>
        db.Belgeler.AsNoTracking().Include(b => b.Basvuru)
            .SingleOrDefaultAsync(b => b.Id == belgeId && b.BasvuruId == basvuruId && b.Basvuru.Durum != BasvuruDurumu.Taslak);
}
