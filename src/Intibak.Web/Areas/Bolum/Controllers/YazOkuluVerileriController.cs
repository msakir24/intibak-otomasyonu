using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.MufredatAktarimi;
using Intibak.Web.Services.YazOkulu;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

/// <summary>
/// Yaz okulu ön kontrollerinin kullandığı veriler: ÖSYM taban puan tabloları (Yönerge Md. 26) ve bölüm derslerinin yıl
/// bazında yaz okulunda açılma durumu (Md. 6, 18). Panele giren her rol görüntüler, komisyon değiştirir.
/// </summary>
[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
[YazOkuluEtkin]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class YazOkuluVerileriController(
    IYazOkuluVerisi veri,
    OsymTabanPuanServisi puanlar,
    DersYazOkuluDurumuServisi dersDurumlari,
    YazOkuluModulu modul,
    IAuthorizationService yetki,
    TimeProvider zaman) : Controller
{
    // Çok hatalı bir dosyanın binlerce satırlık listesi sayfayı şişirmesin; kalan sayı ayrıca yazılır.
    private const int EnFazlaBildirim = 200;

    // Biraz büyük dosya eyleme ulaşsın ve anlaşılır ileti gösterilsin.
    private const long YuklemeIstegiSiniri = 2 * OsymTabanPuanServisi.EnBuyukBoyut;

    private int BuYil => zaman.GetLocalNow().Year;

    // ---- ÖSYM taban puanları ----

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> TabanPuanlari(CancellationToken iptal) => View(await PuanModeli(new YazTabanPuanFormu(), [], iptal));

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    [RequestSizeLimit(YuklemeIstegiSiniri)]
    [RequestFormLimits(MultipartBodyLengthLimit = YuklemeIstegiSiniri)]
    public async Task<IActionResult> TabanPuaniYukle([Bind(Prefix = "Form")] YazTabanPuanFormu form, IFormFile? dosya, CancellationToken iptal)
    {
        var hata = form.Yil is null ? "Tablonun yılını yazın."
            : form.Sinav is null ? "Sınavı seçin (YKS veya DGS)."
            : dosya is null ? "Yüklenecek CSV dosyasını seçin."
            : OsymTabanPuanServisi.YuklemeHatasi(form.Yil.Value, form.Sinav.Value, dosya.FileName, dosya.Length, BuYil);
        if (hata is not null) return View(nameof(TabanPuanlari), await PuanModeli(form, [hata], iptal));

        using var bellek = new MemoryStream();
        await dosya!.CopyToAsync(bellek, iptal);
        var sonuc = await puanlar.YukleAsync(form.Yil!.Value, form.Sinav!.Value, dosya.FileName, bellek.ToArray(), DenetimAktoru.Oturum(User), iptal);
        if (!sonuc.Basarili) return View(nameof(TabanPuanlari), await PuanModeli(form, sonuc.Bildirimler.Select(Metin).ToList(), iptal));

        TempData["Bildirim"] = $"{form.Yil} {YazOkuluGorunumu.SinavAdi(form.Sinav.Value)} tablosu yüklendi: {sonuc.ProgramSayisi} program." +
            (sonuc.Bildirimler.Count == 0 ? "" : $" {sonuc.Bildirimler.Count} uyarı var: {string.Join(' ', sonuc.Bildirimler.Take(3).Select(Metin))}");
        return RedirectToAction(nameof(TabanPuanlari));
    }

    // ---- Derslerin yaz okulu durumu ----

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> DersDurumlari(short? yil, CancellationToken iptal)
    {
        var yillar = new[] { BuYil - 1, BuYil, BuYil + 1 }.Select(y => (short)y).ToList();
        var secili = yil ?? (short)BuYil;
        if (!ModelState.IsValid || !yillar.Contains(secili)) return NotFound();

        var mufredat = await veri.GecerliMufredatAsync(iptal);
        var yayinlandi = (await veri.DonemlerAsync(iptal)).Any(d => d.Yil == secili && d.SonucYayinlanmaZamani is not null);
        var engel = DersYazOkuluDurumuServisi.DegisiklikEngeli(secili, BuYil, yayinlandi);
        return View(new YazDersDurumlariViewModel
        {
            Mufredat = mufredat,
            Yil = secili,
            Yillar = yillar,
            Satirlar = mufredat is null ? [] : await veri.DersDurumlariAsync(mufredat.Id, secili, iptal),
            Engel = engel,
            Duzenleyebilir = engel is null && await KomisyonMu(),
        });
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> DersDurumlariKaydet(YazDersDurumuFormu form, CancellationToken iptal)
    {
        if (!ModelState.IsValid || form.Satirlar.DistinctBy(s => s.DersId).Count() != form.Satirlar.Count) return BadRequest();
        if ((await veri.GecerliMufredatAsync(iptal))?.Id != form.MufredatId)
            return DurumlaraDon(form.Yil, "Geçerli müfredat bu sırada değişti. Durumları yeniden girin.", "");

        var degisenler = form.Satirlar.Where(s => s.Durum != s.Onceki).ToDictionary(s => s.DersId, s => s.Durum);
        if (degisenler.Count == 0) return DurumlaraDon(form.Yil, null, "Değişiklik yok.");
        var hata = await dersDurumlari.KaydetAsync(form.MufredatId, form.Yil, degisenler, DenetimAktoru.Oturum(User), iptal);
        return DurumlaraDon(form.Yil, hata, $"{degisenler.Count} dersin {form.Yil} yaz okulu durumu kaydedildi.");
    }

    // ---- Yardımcılar ----

    private async Task<bool> KomisyonMu() => (await yetki.AuthorizeAsync(User, Politikalar.Komisyon)).Succeeded;

    private RedirectToActionResult DurumlaraDon(short yil, string? hata, string bildirim)
    {
        TempData[hata is null ? "Bildirim" : "Hata"] = hata ?? bildirim;
        return RedirectToAction(nameof(DersDurumlari), new { yil });
    }

    private static string Metin(AktarimBildirimi b)
    {
        var konum = string.Join(", ", new[] { b.Satir is { } satir ? $"{satir}. satır" : null, b.Sutun }.OfType<string>());
        return (b.Duzey == BildirimDuzeyi.Uyari ? "Uyarı — " : "") + (konum.Length == 0 ? b.Mesaj : $"{konum}: {b.Mesaj}");
    }

    private async Task<YazTabanPuanViewModel> PuanModeli(YazTabanPuanFormu form, IReadOnlyList<string> bildirimler, CancellationToken iptal) => new()
    {
        Tablolar = await veri.OsymTablolariAsync(iptal),
        Form = form,
        Bildirimler = bildirimler.Take(EnFazlaBildirim).ToList(),
        GosterilmeyenBildirim = Math.Max(0, bildirimler.Count - EnFazlaBildirim),
        Yukleyebilir = await KomisyonMu(),
        KoduEksikSinavlar = Enum.GetValues<OsymSinavi>().Where(s => modul.BolumProgramKodu(s) is null).Select(YazOkuluGorunumu.SinavAdi).ToList(),
    };
}
