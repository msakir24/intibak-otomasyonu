using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

/// <summary>
/// Öğrenci müfredat sayfasının verisi (yalnızca okuma). Gösterilen müfredat: bölümün geçerli olarak işaretlediği
/// müfredat; geçerli müfredat yoksa en son aktarılan (sayfa bunun henüz geçerli olmadığını açıkça belirtir).
/// Ders içerik metni yalnızca ders sayfasında yüklenir; liste sayfası içeriği taşımaz.
/// </summary>
public class MufredatServisi(IntibakDbContext db)
{
    private Task<Mufredat?> GosterilecekMufredatAsync() =>
        db.Mufredatlar.AsNoTracking()
            .OrderByDescending(m => m.Gecerli)
            .ThenByDescending(m => m.OlusturulmaZamani)
            .ThenByDescending(m => m.Id)
            .FirstOrDefaultAsync();

    public async Task<MufredatViewModel?> OgrenciIcinAsync()
    {
        var mufredat = await GosterilecekMufredatAsync();
        if (mufredat is null) return null;

        // İçerik metni (nvarchar(max)) listede gerekmez; yalnızca durumu okunur.
        var dersler = await db.Dersler.AsNoTracking().Where(d => d.MufredatId == mufredat.Id)
            .Select(d => new Ders
            {
                Id = d.Id, Kod = d.Kod, Ad = d.Ad, Yariyil = d.Yariyil, Kredi = d.Kredi, Akts = d.Akts, Tur = d.Tur,
                OgretimDiliId = d.OgretimDiliId, Sira = d.Sira, TeorikSaat = d.TeorikSaat, UygulamaSaat = d.UygulamaSaat,
                IcerikDurumu = d.IcerikDurumu,
            })
            .ToListAsync();
        var havuzlar = await db.SecmeliHavuzlar.AsNoTracking().Where(h => h.MufredatId == mufredat.Id)
            .Include(h => h.SecimKurallari)
            .Include(h => h.HavuzDersleri)
            .ToListAsync();

        // Bağlantılar, yukarıda yüklenen ders nesnelerine bağlanır.
        var kimlikle = dersler.ToDictionary(d => d.Id);
        foreach (var baglanti in havuzlar.SelectMany(h => h.HavuzDersleri)) baglanti.Ders = kimlikle[baglanti.DersId];
        mufredat.Dersler = dersler;
        mufredat.SecmeliHavuzlar = havuzlar;

        return MufredatGorunumu.Olustur(mufredat,
            await db.OgretimDilleri.AsNoTracking().ToDictionaryAsync(o => o.Id, o => o.Ad),
            await db.HavuzTurleri.AsNoTracking().ToDictionaryAsync(h => h.Id, h => h.Ad));
    }

    /// <summary>Gösterilen müfredattaki bir dersin ayrıntısı; başka müfredatın dersi için null.</summary>
    public async Task<MufredatDersViewModel?> DersAsync(int dersId)
    {
        var mufredat = await GosterilecekMufredatAsync();
        if (mufredat is null) return null;

        var ders = await db.Dersler.AsNoTracking().SingleOrDefaultAsync(d => d.Id == dersId && d.MufredatId == mufredat.Id);
        if (ders is null) return null;

        var dil = await db.OgretimDilleri.AsNoTracking().Where(o => o.Id == ders.OgretimDiliId).Select(o => o.Ad).SingleAsync();
        var havuz = await db.HavuzDersleri.AsNoTracking().Where(b => b.DersId == dersId)
            .Select(b => b.SecmeliHavuz.Ad).FirstOrDefaultAsync();
        var icerikVar = ders.IcerikDurumu is IcerikDurumu.Mevcut or IcerikDurumu.Eksik;

        return new MufredatDersViewModel
        {
            Ders = MufredatGorunumu.Satir(ders, new Dictionary<int, string> { [ders.OgretimDiliId] = dil }),
            Yariyil = ders.Yariyil,
            HavuzAdi = havuz,
            Icerik = icerikVar ? ders.Icerik : null,
            IcerikKaynagi = ders.IcerikKaynagi,
            IcerikAlinmaZamani = ders.IcerikAlinmaZamani,
        };
    }
}
