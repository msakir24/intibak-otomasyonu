using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Web.Areas.Ogrenci.Controllers;

/// <summary>Öğrencinin kendi profili (Yönerge Md. 5). Kullanıcı kimliği yalnızca oturumdan okunur.</summary>
[Area("Ogrenci")]
[Authorize(Policy = Politikalar.Ogrenci)]
public class ProfilimController(UserManager<Kullanici> kullanicilar, OgrenciProfiliServisi profiller, TimeProvider zaman) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var kullanici = await kullanicilar.GetUserAsync(User);
        if (kullanici is null) return Challenge();

        var profil = await profiller.GetirAsync(kullanici.Id);
        var form = profil is null
            ? new ProfilFormu { OgretimTuru = OgretimTuru.Normal } // tek seçenek olduğu için önceden seçili
            : new ProfilFormu
            {
                CepTelefonu = OgrenciProfiliKurallari.TelefonuBicimle(profil.CepTelefonu),
                GirisTuru = profil.GirisTuru,
                GirisYili = profil.GirisYili,
                OgretimTuru = profil.OgretimTuru,
            };
        return View(await Model(kullanici, profil?.GuncellenmeZamani, form));
    }

    [HttpPost]
    public async Task<IActionResult> Index([Bind(Prefix = "Form")] ProfilFormu form)
    {
        var kullanici = await kullanicilar.GetUserAsync(User);
        if (kullanici is null) return Challenge();

        var profil = await profiller.GetirAsync(kullanici.Id);
        if (!await profiller.DuzenlenebilirMiAsync(kullanici.Id))
        {
            ModelState.AddModelError(string.Empty, "Gönderilmiş başvurunuz olduğu için profil değiştirilemez.");
            return View(await Model(kullanici, profil?.GuncellenmeZamani, form));
        }

        var telefon = OgrenciProfiliKurallari.TelefonuNormallestir(form.CepTelefonu);
        if (form.CepTelefonu is not null && telefon is null)
        {
            ModelState.AddModelError("Form.CepTelefonu", "Cep telefonunu 05XX XXX XX XX biçiminde girin.");
        }
        // Model bağlayıcı tanımsız sayıları da enum'a çevirir; yalnızca listedeki değerler kabul edilir.
        if (form.GirisTuru is { } g && !Enum.IsDefined(g))
        {
            ModelState.AddModelError("Form.GirisTuru", "Listeden bir giriş türü seçin.");
        }
        if (form.OgretimTuru is { } o && !Enum.IsDefined(o))
        {
            ModelState.AddModelError("Form.OgretimTuru", "Listeden bir öğretim türü seçin.");
        }
        var buYil = zaman.GetLocalNow().Year;
        if (form.GirisYili is { } yil && !OgrenciProfiliKurallari.GirisYiliGecerliMi(yil, buYil))
        {
            ModelState.AddModelError("Form.GirisYili",
                $"Giriş yılı {OgrenciProfiliKurallari.EnErkenGirisYili} ile {buYil} arasında olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            return View(await Model(kullanici, profil?.GuncellenmeZamani, form));
        }

        await profiller.KaydetAsync(kullanici.Id, telefon!, form.GirisTuru!.Value, (short)form.GirisYili!.Value, form.OgretimTuru!.Value);
        TempData["ProfilKaydedildi"] = true;
        return RedirectToAction(nameof(Index));
    }

    private async Task<ProfilViewModel> Model(Kullanici kullanici, DateTime? guncellenme, ProfilFormu form) => new()
    {
        OgrenciNo = kullanici.UserName ?? string.Empty,
        AdSoyad = kullanici.AdSoyad,
        KurumsalEposta = kullanici.Email,
        Dolduruldu = guncellenme is not null,
        Duzenlenebilir = await profiller.DuzenlenebilirMiAsync(kullanici.Id),
        GuncellenmeZamani = guncellenme,
        Form = form,
    };
}
