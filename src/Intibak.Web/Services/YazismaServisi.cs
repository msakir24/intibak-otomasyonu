using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Ciktilar;
using Intibak.Web.Services.Panel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Intibak.Web.Services;

public sealed class YazismaServisi(IntibakDbContext db, IDenetimKaydi denetim, TimeProvider zaman)
{
    private const string Degisti = YazismaKurallari.Degisti;
    private const string ArsivDonemi = "Arşiv dönemindeki yazılar yalnızca görüntülenebilir.";
    public DateOnly Bugun => TurkiyeZamani.Gun(zaman.GetUtcNow().UtcDateTime);

    public async Task<string?> GelenAsync(int donem, int id, string? surum, string? sayi, DateOnly tarih,
        int[] secim, DenetimAktoru aktor, CancellationToken ct)
    {
        if (!await GuncelDonemMiAsync(donem, ct)) return ArsivDonemi;
        sayi = sayi?.Trim();
        if (YazismaKurallari.GelenHatasi(sayi, tarih, Bugun, secim.Length) is { } girdiHatasi) return girdiHatasi;

        var yazi = id == 0 ? new GelenYazi { DonemId = donem, Sayi = sayi! }
            : await db.GelenYazilar.SingleOrDefaultAsync(y => y.Id == id && y.DonemId == donem, ct);
        if (yazi == null || (id != 0 && !YazismaKurallari.SurumUyuyorMu(yazi.Surum, surum))) return Degisti;

        var kayitlar = await db.MuafiyetBasvurulari.Where(b => b.DonemId == donem
            && b.Durum != BasvuruDurumu.Taslak && (secim.Contains(b.Id) || (id != 0 && b.GelenYaziId == id)))
            .ToListAsync(ct);
        var secilen = secim.ToHashSet();
        if (kayitlar.Count(b => secilen.Contains(b.Id)) != secim.Length ||
            kayitlar.Any(b => b.UstYaziId != null || b.Durum >= BasvuruDurumu.UstYaziHazir ||
                (b.GelenYaziId != null && b.GelenYaziId != id))) return Degisti;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var eski = kayitlar.Where(b => b.GelenYaziId != null).Select(b => b.Id).ToArray();
        if (id == 0) db.GelenYazilar.Add(yazi);
        yazi.Sayi = sayi!;
        yazi.Tarih = tarih;
        yazi.Guncellendi = zaman.GetUtcNow().UtcDateTime;
        foreach (var b in kayitlar)
        {
            if (secilen.Contains(b.Id)) b.GelenYazi = yazi;
            else b.GelenYaziId = null;
            b.GuncellenmeZamani = yazi.Guncellendi;
        }
        try
        {
            await db.SaveChangesAsync(ct);
            await denetim.YazAsync(IslemTuru.GelenYaziKaydedildi, aktor, new { yazi.Id, donem, eski, secim });
            await tx.CommitAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException) { return Degisti; }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "Bu tarih ve sayıyla kayıtlı bir yazı var. Mevcut yazıyı düzenleyin.";
        }
    }

    public async Task<string?> HazirlaAsync(int donem, DateOnly tarih, DateOnly toplanti, TimeOnly? saat,
        string[] secim, DenetimAktoru aktor, CancellationToken ct)
    {
        if (!await GuncelDonemMiAsync(donem, ct)) return ArsivDonemi;
        if (YazismaKurallari.UstYaziHatasi(tarih, toplanti, saat, Bugun, secim.Length) is { } girdiHatasi) return girdiHatasi;
        if (YazismaKurallari.SecimAyir(secim) is not { } surumler) return Degisti;
        var ids = surumler.Keys.ToArray();
        var liste = await db.MuafiyetBasvurulari
            .Where(b => b.DonemId == donem && ids.Contains(b.Id) && b.Durum == BasvuruDurumu.KararHazir && b.UstYaziId == null)
            .Include(b => b.Donem).Include(b => b.GelenYazi).Include(b => b.Ogrenci)
            .Include(b => b.Mufredat).ThenInclude(m => m!.Dersler) // karar eki bütün müfredat satırlarını içerir (Md. 14)
            .Include(b => b.Eslestirmeler).ThenInclude(e => e.Kaynaklar).ThenInclude(k => k.TranskriptDersi)
            .Include(b => b.Eslestirmeler).ThenInclude(e => e.Hedefler).ThenInclude(h => h.Ders)
            .OrderBy(b => b.BasvuruNo).AsSplitQuery().ToListAsync(ct);
        if (liste.Count != ids.Length || liste.Any(b => !YazismaKurallari.SurumUyuyorMu(b.SurumDamgasi, surumler[b.Id])))
            return Degisti;
        var ilgiler = liste.Where(b => b.GelenYazi != null).Select(b => b.GelenYazi!).DistinctBy(y => y.Id)
            .OrderBy(y => y.Tarih).ThenBy(y => y.Sayi).Select(y => new YaziIlgisi(y.Sayi, y.Tarih)).ToList();
        if (YazismaKurallari.IlgiHatasi(ilgiler.Select(y => y.Tarih), tarih) is { } ilgiHatasi) return ilgiHatasi;
        var d = liste[0].Donem!;
        var turler = liste.Select(b => OgrenciProfiliKurallari.Ad(b.KayitSekli!.Value)).Distinct();
        var ogrenciler = liste.Select(b => new UstYaziOgrencisi(b.BasvuruNo, b.Ogrenci.UserName!, b.Ogrenci.AdSoyad,
            b.MuafAkts!.Value, b.IntibakSinifi!.Value, b.IntibakYariyili!.Value)).ToList();
        var ust = new UstYazi { DonemId = donem, Tarih = tarih, Toplanti = toplanti, Saat = saat!.Value }; // UstYaziHatasi boş saati reddeder
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.UstYazilar.Add(ust);
        await db.SaveChangesAsync(ct);
        using var pdf = new PdfDocument();
        var belgeAyarlari = BelgeAyarlariServisi.IcerigiOku(await BelgeAyarlariServisi.KaydiOkuAsync(db, ct));
        Ekle(pdf, UstYaziPdf.Olustur(ust.Id, ilgiler, BasvuruKurallari.DonemAdi(d.AkademikYil, d.Tur),
            tarih, toplanti, saat.Value, string.Join(", ", turler), ogrenciler, belgeAyarlari));
        foreach (var b in liste)
        {
            ct.ThrowIfCancellationRequested();
            Ekle(pdf, new KomisyonKarari(b, BasvuruPaneliGorunumu.Ayrinti(b, null)).Pdf());
            b.Durum = BasvuruDurumu.UstYaziHazir;
            b.UstYaziId = ust.Id;
            b.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        }
        using var akis = new MemoryStream();
        pdf.Save(akis, false);
        ust.Pdf = akis.ToArray();
        try
        {
            await denetim.YazAsync(IslemTuru.UstYaziHazirlandi, aktor, new { ust.Id, donem, ids });
            await tx.CommitAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException) { return Degisti; }
    }

    private static void Ekle(PdfDocument hedef, byte[] veri)
    {
        using var akis = new MemoryStream(veri);
        using var kaynak = PdfReader.Open(akis, PdfDocumentOpenMode.Import);
        foreach (var sayfa in kaynak.Pages) hedef.AddPage(sayfa);
    }

    public async Task<string?> GonderildiAsync(int donem, int id, DenetimAktoru aktor, CancellationToken ct)
    {
        if (!await GuncelDonemMiAsync(donem, ct)) return ArsivDonemi;
        var yazi = await db.UstYazilar.Include(y => y.Basvurular).AsSplitQuery()
            .SingleOrDefaultAsync(y => y.Id == id && y.DonemId == donem, ct);
        if (yazi == null || yazi.Gonderildi != null || yazi.Basvurular.Count == 0 ||
            yazi.Basvurular.Any(b => b.DonemId != donem || b.Durum != BasvuruDurumu.UstYaziHazir)) return Degisti;
        yazi.Gonderildi = zaman.GetUtcNow().UtcDateTime;
        foreach (var b in yazi.Basvurular)
        {
            b.Durum = BasvuruDurumu.DekanligaGonderildi;
            b.GuncellenmeZamani = yazi.Gonderildi.Value;
        }
        try
        {
            await denetim.YazAsync(IslemTuru.DekanligaGonderildi, aktor, new { id, donem });
            return null;
        }
        catch (DbUpdateConcurrencyException) { return Degisti; }
    }

    public async Task<bool> GuncelDonemMiAsync(int donem, CancellationToken ct) =>
        BasvuruKurallari.GuncelDonemMi(await db.Donemler.AsNoTracking().SingleOrDefaultAsync(d => d.Id == donem, ct), Bugun);
}
