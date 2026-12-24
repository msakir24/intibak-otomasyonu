using Intibak.Web.Domain;
using Intibak.Web.Services.Panel;
using Intibak.Web.Services.YapayZeka;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

// Başvuru bağlamında ders içeriği karşılaştırma (AŞ9.2). Yalnızca öneridir: hiçbir şey kaydetmez, karar ve eşleştirme
// alanlarına dokunmaz; yapıştırılan metin günlüğe yazılmaz. Kayıt erişimi ayrıntı sayfasıyla aynı kayda dayalı yetkiden
// geçer. POST yalnızca komisyonundur; metin adres satırında taşınmasın diye hesaplama POST ile istenir.
[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
public class IcerikKarsilastirmaController(IBasvuruPaneliVerisi veri, IAuthorizationService yetki,
    IcerikKarsilastirmaServisi karsilastirma) : Controller
{
    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(int id) =>
        await ModelAsync(id) is { } model ? View(model) : NotFound();

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(int id, string? metin, int? secilenDersId, int? onerilenDersId, CancellationToken iptal)
    {
        if (await ModelAsync(id) is not { } model) return NotFound();

        // Sıralama listesindeki düğme, açılır listedeki seçimden önce gelir. Tarayıcı satır sonunu iki karakter gönderir;
        // sınır, metin kutusundaki sayımla aynı olsun diye tek karaktere indirilir.
        model = model with { Metin = metin?.ReplaceLineEndings("\n"), SecilenDersId = onerilenDersId ?? secilenDersId };

        if (model.Dersler.Count == 0) return View(model);
        if (string.IsNullOrWhiteSpace(model.Metin) || !model.Metin.Any(char.IsLetter))
            return View(model with { Hata = "Karşı dersin içerik metnini yapıştırın." });
        if (model.Metin.Length > IcerikKarsilastirmaServisi.EnFazlaMetinUzunlugu)
            return View(model with { Hata = $"Metin en fazla {IcerikKarsilastirmaServisi.EnFazlaMetinUzunlugu} karakter olabilir." });

        var sonuc = await karsilastirma.KarsilastirAsync(model.Metin, model.Dersler, model.SecilenDersId, iptal);
        return View(sonuc is null
            ? model with { Hata = "Karşılaştırma şu anda hesaplanamıyor." }
            : model with { Sonuc = sonuc });
    }

    // Erişilemeyen kayıt "bulunamadı" sayılır (taslak personele kapalıdır).
    private async Task<IcerikKarsilastirmaModeli?> ModelAsync(int id)
    {
        var basvuru = await veri.BasvuruAsync(id);
        if (basvuru is null || !(await yetki.AuthorizeAsync(User, basvuru, KayitIslemleri.Goruntule)).Succeeded) return null;

        return new IcerikKarsilastirmaModeli
        {
            BasvuruId = basvuru.Id,
            BasvuruNo = basvuru.BasvuruNo,
            AdSoyad = basvuru.Ogrenci.AdSoyad,
            MufredatAdi = basvuru.Mufredat?.Ad,
            Dersler = (basvuru.Mufredat?.Dersler ?? [])
                .Where(d => IcerikKarsilastirmaServisi.KarsilastirilabilirMi(d.Icerik))
                .OrderBy(d => d.Kod, StringComparer.Ordinal)
                .Select(d => new KarsilastirmaDersi(d.Id, d.Kod, d.Ad, d.Icerik!))
                .ToList(),
            KarsilastirmaYapabilir = User.IsInRole(Roller.KomisyonUyesi) || User.IsInRole(Roller.KomisyonBaskani),
        };
    }
}
