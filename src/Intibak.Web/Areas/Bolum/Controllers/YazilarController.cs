using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Areas.Bolum.Controllers;

[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class YazilarController(IntibakDbContext db, YazismaServisi servis, IDenetimKaydi denetim) : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Index(int donem, int? duzenle, CancellationToken ct)
    {
        var d = await db.Donemler.AsNoTracking().SingleOrDefaultAsync(x => x.Id == donem, ct);
        if (d == null) return NotFound();
        var arsiv = !BasvuruKurallari.GuncelDonemMi(d, servis.Bugun);
        if (arsiv && duzenle != null) return NotFound();
        var liste = await db.MuafiyetBasvurulari.AsNoTracking()
            .Where(b => b.DonemId == donem && b.Durum != BasvuruDurumu.Taslak)
            .OrderByDescending(b => b.GelenYazi!.Tarih).ThenBy(b => b.BasvuruNo)
            .Select(b => new YaziTalebi(b.Id, b.BasvuruNo, b.Ogrenci.UserName!, b.Ogrenci.AdSoyad,
                b.Durum, b.SurumDamgasi, b.GelenYazi, b.UstYaziId)).ToListAsync(ct);
        var gelen = liste.FirstOrDefault(b => b.Gelen?.Id == duzenle)?.Gelen;
        if (duzenle != null && (gelen == null || liste.Any(b => b.Gelen?.Id == duzenle && b.UstId != null)))
            return NotFound();
        var ust = await db.UstYazilar.AsNoTracking().Where(y => y.DonemId == donem)
            .OrderByDescending(y => y.Id)
            .Select(y => new UstYaziOzeti(y.Id, y.Tarih, y.Gonderildi, y.Basvurular.Count)).ToListAsync(ct);
        return View(new YazilarModeli(donem, BasvuruKurallari.DonemAdi(d.AkademikYil, d.Tur),
            servis.Bugun, liste, ust, gelen, arsiv));
    }

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Pdf(int id, CancellationToken ct)
    {
        var yazi = await db.UstYazilar.Where(y => y.Id == id)
            .Select(y => new { y.Pdf, y.DonemId, Satir = y.Basvurular.Count }).SingleOrDefaultAsync(ct);
        if (yazi?.Pdf is not { } pdf) return NotFound();
        await denetim.YazAsync(IslemTuru.BelgeIndirildi, DenetimAktoru.Oturum(User),
            new { cikti = "UstYaziPdf", ustYaziId = id, donem = yazi.DonemId, satir = yazi.Satir });
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(pdf, "application/pdf", $"ust-yazi-{id}.pdf");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> Gelen(int donem, int id, string? surum, string? sayi, DateOnly tarih,
        int[] secim, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        if (!await servis.GuncelDonemMiAsync(donem, ct)) return NotFound();
        return Sonuc(donem, await servis.GelenAsync(donem, id, surum, sayi, tarih, secim,
            DenetimAktoru.Oturum(User), ct), "Gelen yazı kaydedildi.");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> Hazirla(int donem, DateOnly tarih, DateOnly toplanti, TimeOnly? saat,
        string[] secim, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        if (!await servis.GuncelDonemMiAsync(donem, ct)) return NotFound();
        return Sonuc(donem, await servis.HazirlaAsync(donem, tarih, toplanti, saat, secim,
            DenetimAktoru.Oturum(User), ct), "Üst yazı ve karar ekleri hazır.");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> Gonderildi(int donem, int id, bool onay, CancellationToken ct)
    {
        if (!ModelState.IsValid || !onay) return BadRequest();
        if (!await servis.GuncelDonemMiAsync(donem, ct)) return NotFound();
        return Sonuc(donem, await servis.GonderildiAsync(donem, id, DenetimAktoru.Oturum(User), ct),
            "EBYS gönderimi kaydedildi.");
    }

    private IActionResult Sonuc(int donem, string? hata, string bildirim)
    {
        TempData[hata == null ? "Bildirim" : "Hata"] = hata ?? bildirim;
        return RedirectToAction(nameof(Index), new { donem });
    }
}
