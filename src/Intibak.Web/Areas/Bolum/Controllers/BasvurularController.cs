using System.Security.Claims;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.Ciktilar;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.Panel;
using Intibak.Web.Services.YapayZeka;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Bolum.Controllers;

// Gönderilmiş başvuruları görüntüleme (B6.3) ve komisyon değerlendirmesi (AŞ2). Her kayıt erişimi ayrıca kayda dayalı
// yetkiden geçer (taslak personele kapalıdır); erişilemeyen kayıt "bulunamadı" döner, varlığı açığa çıkmaz.
[Area("Bolum")]
[Authorize(Policy = Politikalar.BolumPaneli)]
public class BasvurularController(IBasvuruPaneliVerisi veri, BelgeServisi belgeler, IAuthorizationService yetki,
    KomisyonDegerlendirmeServisi komisyon, BasvuruSureTakibi sureTakibi, IcerikKarsilastirmaServisi yapayZeka,
    IDenetimKaydi denetim) : Controller
{
    private const string ExcelTuru = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Index(int donem, string? ara, BasvuruDurumu? durum, BasvuruSureDurumu? sure = null)
    {
        if (await veri.DonemAsync(donem) is not { } secilen) return NotFound();
        return View(BasvuruPaneliGorunumu.Liste(secilen, await veri.ListeAsync(donem), ara, durum, sureTakibi, sure) with
        {
            Arsiv = !BasvuruKurallari.GuncelDonemMi(secilen, sureTakibi.Bugun),
        });
    }

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> Csv(int donem, string? ara, BasvuruDurumu? durum, BasvuruSureDurumu? sure = null) =>
        ListeIndirAsync(donem, ara, durum, sure, excel: false);

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> Excel(int donem, string? ara, BasvuruDurumu? durum, BasvuruSureDurumu? sure = null) =>
        ListeIndirAsync(donem, ara, durum, sure, excel: true);

    private async Task<IActionResult> ListeIndirAsync(int donem, string? ara, BasvuruDurumu? durum, BasvuruSureDurumu? sure, bool excel)
    {
        if (await veri.DonemAsync(donem) is not { } secilen) return NotFound();
        var liste = BasvuruPaneliGorunumu.Liste(secilen, await veri.ListeAsync(donem), ara, durum, sureTakibi, sure);
        var dosya = excel ? BasvuruListesiExcel.Olustur(liste) : BasvuruListesiCsv.Olustur(liste);

        // Kayıt yazılamazsa dosya verilmez (BelgeServisi ile aynı). Arama metni kişisel veri olabilir; yalnızca kullanıldığı yazılır.
        await denetim.YazAsync(IslemTuru.BelgeIndirildi, DenetimAktoru.Oturum(User), new
        {
            cikti = excel ? "BasvuruListesiExcel" : "BasvuruListesiCsv",
            donem,
            satir = liste.Satirlar.Count,
            durum = liste.Durum?.ToString(),
            sure = liste.Sure?.ToString(),
            aramaKullanildi = liste.Ara is not null,
        });
        return excel
            ? File(dosya, ExcelTuru, $"basvurular-donem-{donem}.xlsx")
            : File(dosya, "text/csv; charset=utf-8", $"basvurular-donem-{donem}.csv");
    }

    /// <param name="kaynak">Öneriden seçilen transkript dersleri; yeni eşleştirme formunda seçili gelir, kaydedilmez.</param>
    /// <param name="hedef">Öneriden seçilen bölüm dersleri.</param>
    /// <param name="notTaslagi">Not kutusu, kayıtlı kararlardan üretilen taslakla açılır; kaydetmek komisyonundur.</param>
    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    public async Task<IActionResult> Ayrinti(int id, int[]? kaynak = null, int[]? hedef = null, bool notTaslagi = false)
    {
        var basvuru = await veri.BasvuruAsync(id);
        if (basvuru is null || !(await yetki.AuthorizeAsync(User, basvuru, KayitIslemleri.Goruntule)).Succeeded) return NotFound();
        var model = await AyrintiModeliAsync(basvuru);
        return View(model with
        {
            SeciliKaynaklar = model.YeniKaynakSecenekleri.Select(k => k.Id).Intersect(kaynak ?? []).ToList(),
            SeciliHedefler = model.YeniHedefSecenekleri.Select(h => h.Id).Intersect(hedef ?? []).ToList(),
            NotTaslagi = notTaslagi ? BasvuruOzeti.NotTaslagi(basvuru, basvuru.KomisyonNotu) : null,
        });
    }

    // Eşleştirme önerisi (AŞ9.3): karşı derse en yakın bölüm dersleri ve kural kontrolleri aynı sayfada gösterilir. Hiçbir
    // şey kaydetmez; yapıştırılan içerik adres satırına ve günlüğe girmesin diye POST ile istenir.
    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> EslestirmeOner(int id, int[]? kaynakIdleri, string? icerik, CancellationToken iptal)
    {
        if (!await KomisyonYetkisiVarMiAsync(id) || await veri.BasvuruAsync(id) is not { } basvuru) return NotFound();
        var model = await AyrintiModeliAsync(basvuru);
        // Karar bu arada tamamlanmış olabilir; sayfa güncel durumuyla açılır.
        if (!model.DegerlendirmeAcik) return RedirectToAction(nameof(Ayrinti), new { id });

        // Yalnızca talep edilmiş ve henüz eşleştirilmemiş dersler; formla gelen başka kimlikler yok sayılır.
        var secili = model.YeniKaynakSecenekleri.Select(k => k.Id).Intersect(kaynakIdleri ?? []).ToHashSet();
        icerik = icerik?.ReplaceLineEndings("\n");
        model = model with { OneriKaynaklari = [.. secili], OneriIcerigi = icerik };

        if (secili.Count == 0) return OneriHatasi("Öneri için en az bir transkript dersi seçin.");
        if (icerik?.Length > IcerikKarsilastirmaServisi.EnFazlaMetinUzunlugu)
            return OneriHatasi($"Metin en fazla {IcerikKarsilastirmaServisi.EnFazlaMetinUzunlugu} karakter olabilir.");
        if (!string.IsNullOrWhiteSpace(icerik) && !icerik.Any(char.IsLetter))
            return OneriHatasi("Ders içeriğinde konu bulunamadı.");

        var kaynaklar = basvuru.TranskriptDersleri.Where(d => secili.Contains(d.Id)).OrderBy(d => d.Sira).ThenBy(d => d.Id).ToList();
        var secilebilir = model.YeniHedefSecenekleri.Select(h => h.Id).ToHashSet();
        var dersler = basvuru.Mufredat!.Dersler.Where(d => secilebilir.Contains(d.Id)).ToDictionary(d => d.Id);
        var siralama = await yapayZeka.EnYakinlarAsync(
            string.Join(", ", kaynaklar.Select(k => DersAdi.ModelMetni(k.Ad, k.YabanciDil))), icerik,
            dersler.Values.OrderBy(d => d.Kod, StringComparer.Ordinal).Select(d => new OneriDersi(d.Id, d.Ad, d.Icerik)).ToList(), iptal);

        if (siralama is null) return OneriHatasi("Öneri şu anda hesaplanamıyor. Eşleştirmeyi aşağıdan elle yapabilirsiniz.");
        if (siralama.Count == 0) return OneriHatasi("Sıralanabilecek bölüm dersi yok.");
        return View(nameof(Ayrinti), model with
        {
            Oneri = EslestirmeOnerisi.Olustur(kaynaklar, siralama.Select(d => dersler[d]).ToList(), model.MuafAkts, model.SinirAkts),
        });

        ViewResult OneriHatasi(string hata) => View(nameof(Ayrinti), model with { OneriHatasi = hata });
    }

    private async Task<BasvuruDegerlendirmeViewModel> AyrintiModeliAsync(MuafiyetBasvurusu basvuru)
    {
        var gorunum = BasvuruPaneliGorunumu.Ayrinti(basvuru, await veri.ProfilAsync(basvuru.OgrenciKullaniciId), sureTakibi);
        var hatalar = TempData["KomisyonHatalari"] is string hataMetni
            ? hataMetni.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            : [];
        return KomisyonDegerlendirmeGorunumu.Olustur(basvuru, gorunum,
            TempData["KomisyonBildirimi"] as string, hatalar) with
        {
            Arsiv = !BasvuruKurallari.GuncelDonemMi(basvuru.Donem, sureTakibi.Bugun),
            Ozet = BasvuruOzeti.Olustur(basvuru),
        };
    }

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Belge(int id, int belgeId)
    {
        var belge = await veri.BelgeAsync(id, belgeId);
        if (belge is null || !(await yetki.AuthorizeAsync(User, belge, KayitIslemleri.Goruntule)).Succeeded) return NotFound();

        // Öğrenci tarafındaki gibi indirme olarak verilir ve türü tahmin ettirilmez.
        Response.Headers.XContentTypeOptions = "nosniff";
        var akis = await belgeler.IndirmekIcinAcAsync(belge, DenetimAktoru.Oturum(User));
        return akis is null ? NotFound() : File(akis, "application/pdf", belge.OrijinalAd);
    }

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> KararPdf(int id) => KararIndirAsync(id, excel: false);

    [HttpGet]
    [Authorize(Policy = Politikalar.BasvuruGoruntuleme)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> KararExcel(int id) => KararIndirAsync(id, excel: true);

    private async Task<IActionResult> KararIndirAsync(int id, bool excel)
    {
        var b = await veri.BasvuruAsync(id);
        if (b is not { Durum: BasvuruDurumu.KararHazir or BasvuruDurumu.UstYaziHazir or BasvuruDurumu.DekanligaGonderildi, MuafAkts: not null, KararTamamlanmaZamani: not null }
            || !(await yetki.AuthorizeAsync(User, b, KayitIslemleri.Goruntule)).Succeeded)
            return NotFound();

        var karar = new KomisyonKarari(b, BasvuruPaneliGorunumu.Ayrinti(b, await veri.ProfilAsync(b.OgrenciKullaniciId)));
        var dosya = excel ? karar.Excel() : karar.Pdf();
        await denetim.YazAsync(IslemTuru.BelgeIndirildi, DenetimAktoru.Oturum(User),
            new { cikti = excel ? "KomisyonKarariExcel" : "KomisyonKarariPdf", basvuruId = b.Id, donem = b.DonemId, satir = karar.SatirSayisi }, b.Id);
        Response.Headers.XContentTypeOptions = "nosniff";
        return excel
            ? File(dosya, ExcelTuru, $"komisyon-karari-{id}.xlsx")
            : File(dosya, "application/pdf", $"komisyon-karari-{id}.pdf");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> EslestirmeKaydet(int id, EslestirmeFormu form, CancellationToken iptal)
    {
        if (!await KomisyonYetkisiVarMiAsync(id)) return NotFound();
        if (!SurumCoz(form.SurumDamgasi, out var surum)) return SurumHatasi(id);
        var sonuc = await komisyon.EslestirmeKaydetAsync(id, surum, IslemiYapan,
            new EslestirmeTalebi(form.EslestirmeId, form.KaynakIdleri ?? [], form.HedefIdleri ?? [], form.Karar), iptal);
        return SonucaDon(id, sonuc, "Eşleştirme kaydedildi.");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> EslestirmeSil(int id, int eslestirmeId, KomisyonSurumFormu form, CancellationToken iptal)
    {
        if (!await KomisyonYetkisiVarMiAsync(id)) return NotFound();
        if (!SurumCoz(form.SurumDamgasi, out var surum)) return SurumHatasi(id);
        var sonuc = await komisyon.EslestirmeSilAsync(id, eslestirmeId, surum, IslemiYapan, iptal);
        return SonucaDon(id, sonuc, "Eşleştirme kaldırıldı.");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> KararGir(int id, KomisyonKararFormu form, CancellationToken iptal)
    {
        if (!await KomisyonYetkisiVarMiAsync(id)) return NotFound();
        if (!SurumCoz(form.SurumDamgasi, out var surum)) return SurumHatasi(id);
        var sonuc = await komisyon.KararGirAsync(id, form.EslestirmeId, form.Karar, surum, IslemiYapan, iptal);
        return SonucaDon(id, sonuc, "Karar kaydedildi.");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> KomisyonNotuKaydet(int id, KomisyonNotFormu form, CancellationToken iptal)
    {
        if (!await KomisyonYetkisiVarMiAsync(id)) return NotFound();
        if (!SurumCoz(form.SurumDamgasi, out var surum)) return SurumHatasi(id);
        var sonuc = await komisyon.KomisyonNotuKaydetAsync(id, form.Not, surum, IslemiYapan, iptal);
        return SonucaDon(id, sonuc, "Komisyon notu kaydedildi.");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> KarariTamamla(int id, KomisyonTamamlamaFormu form, CancellationToken iptal)
    {
        if (!await KomisyonYetkisiVarMiAsync(id)) return NotFound();
        if (!SurumCoz(form.SurumDamgasi, out var surum)) return SurumHatasi(id);
        var sonuc = await komisyon.KarariTamamlaAsync(id, form.Sinif, form.Yariyil, surum, IslemiYapan, iptal);
        return SonucaDon(id, sonuc, "Karar hazırlandı. Bu, Fakülte Yönetim Kurulu kararı değildir.");
    }

    [HttpPost]
    [Authorize(Policy = Politikalar.Komisyon)]
    public async Task<IActionResult> KarariYenidenAc(int id, KomisyonSurumFormu form, CancellationToken iptal)
    {
        if (!await KomisyonYetkisiVarMiAsync(id)) return NotFound();
        if (!SurumCoz(form.SurumDamgasi, out var surum)) return SurumHatasi(id);
        var sonuc = await komisyon.KarariYenidenAcAsync(id, surum, IslemiYapan, iptal);
        return SonucaDon(id, sonuc, "Karar yeniden incelemeye açıldı.");
    }

    private IslemYapan IslemiYapan => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("Oturumda kullanıcı kimliği yok."),
        User.Identity?.Name ?? "",
        User.FindFirstValue(ClaimTypes.Role) ?? "");

    private async Task<bool> KomisyonYetkisiVarMiAsync(int id)
    {
        var basvuru = await veri.BasvuruAsync(id);
        return basvuru is not null && BasvuruKurallari.GuncelDonemMi(basvuru.Donem, sureTakibi.Bugun)
            && (await yetki.AuthorizeAsync(User, basvuru, KayitIslemleri.Degerlendir)).Succeeded;
    }

    private static bool SurumCoz(string? kodlanmis, out byte[] surum)
    {
        try { surum = Convert.FromBase64String(kodlanmis ?? ""); }
        catch (FormatException) { surum = []; return false; }
        return surum.Length == 8;
    }

    private IActionResult SurumHatasi(int id)
    {
        TempData["KomisyonHatalari"] = "Başvuru sürümü okunamadı. Sayfayı yenileyip yeniden deneyin.";
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    private IActionResult SonucaDon(int id, KomisyonIslemSonucu sonuc, string basariliIletisi)
    {
        if (sonuc.Basarili) TempData["KomisyonBildirimi"] = basariliIletisi;
        else TempData["KomisyonHatalari"] = string.Join('\n', sonuc.Hatalar);
        return RedirectToAction(nameof(Ayrinti), new { id });
    }
}
