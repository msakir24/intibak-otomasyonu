using System.Security.Claims;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Yetkilendirme;

// Politikalar ve kayda dayalı yetki; veritabanı kullanılmaz. Kimlikler sentetiktir.
public class YetkiTestleri
{
    private sealed record Kayit(string OgrenciKullaniciId, bool GonderildiMi = true) : IOgrenciKaydi;

    private static readonly IAuthorizationService Yetki = YetkiServisi();

    private static IAuthorizationService YetkiServisi()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationBuilder().PolitikalariEkle();
        services.AddSingleton<IAuthorizationHandler, KayitYetkiIsleyicisi>();
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal Kullanici(string id, params string[] roller) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, id), .. roller.Select(r => new Claim(ClaimTypes.Role, r))],
            authenticationType: "Test"));

    private static readonly ClaimsPrincipal Anonim = new(new ClaimsIdentity());

    // ---- Rol politikaları ----

    public static TheoryData<string, string, bool> PolitikaTablosu => new()
    {
        { Politikalar.Ogrenci, Roller.Ogrenci, true },
        { Politikalar.Ogrenci, Roller.KomisyonUyesi, false },
        { Politikalar.Ogrenci, Roller.SistemYoneticisi, false },
        { Politikalar.Komisyon, Roller.KomisyonUyesi, true },
        { Politikalar.Komisyon, Roller.KomisyonBaskani, true },
        { Politikalar.Komisyon, Roller.BolumBaskani, false },
        { Politikalar.Komisyon, Roller.Ogrenci, false },
        { Politikalar.KuralAyarlari, Roller.KomisyonBaskani, true },
        { Politikalar.KuralAyarlari, Roller.KomisyonUyesi, false },
        { Politikalar.KuralAyarlari, Roller.BolumBaskani, false },
        { Politikalar.BelgeAyarlari, Roller.KomisyonBaskani, true },
        { Politikalar.BelgeAyarlari, Roller.BolumBaskani, true },
        { Politikalar.BelgeAyarlari, Roller.KomisyonUyesi, false },
        { Politikalar.BelgeAyarlari, Roller.Ogrenci, false },
        { Politikalar.BelgeAyarlari, Roller.SistemYoneticisi, false },
        { Politikalar.MufredatYonetimi, Roller.BolumBaskani, true },
        { Politikalar.MufredatYonetimi, Roller.KomisyonBaskani, false },
        { Politikalar.SistemYonetimi, Roller.SistemYoneticisi, true },
        { Politikalar.SistemYonetimi, Roller.BolumBaskani, false },
        { Politikalar.BolumPaneli, Roller.KomisyonUyesi, true },
        { Politikalar.BolumPaneli, Roller.KomisyonBaskani, true },
        { Politikalar.BolumPaneli, Roller.BolumBaskani, true },
        { Politikalar.BolumPaneli, Roller.Ogrenci, false },
        { Politikalar.BolumPaneli, Roller.SistemYoneticisi, false },
        { Politikalar.BasvuruGoruntuleme, Roller.KomisyonUyesi, true },
        { Politikalar.BasvuruGoruntuleme, Roller.KomisyonBaskani, true },
        { Politikalar.BasvuruGoruntuleme, Roller.BolumBaskani, true },
        { Politikalar.BasvuruGoruntuleme, Roller.Ogrenci, false },
        { Politikalar.BasvuruGoruntuleme, Roller.SistemYoneticisi, false },
    };

    [Theory]
    [MemberData(nameof(PolitikaTablosu))]
    public async Task RolPolitikalari(string politika, string rol, bool beklenen)
    {
        var sonuc = await Yetki.AuthorizeAsync(Kullanici("k1", rol), politika);
        Assert.Equal(beklenen, sonuc.Succeeded);
    }

    [Theory]
    [InlineData(Politikalar.Ogrenci)]
    [InlineData(Politikalar.Komisyon)]
    [InlineData(Politikalar.SistemYonetimi)]
    [InlineData(Politikalar.BolumPaneli)]
    [InlineData(Politikalar.BasvuruGoruntuleme)]
    public async Task OturumAcmamisKullaniciHicbirPolitikadanGecemez(string politika)
    {
        Assert.False((await Yetki.AuthorizeAsync(Anonim, politika)).Succeeded);
    }

    // ---- Kayda dayalı yetki ----

    [Fact]
    public async Task OgrenciKendiKaydiniGorurVeDuzenler()
    {
        var ogrenci = Kullanici("ogr-1", Roller.Ogrenci);
        var kayit = new Kayit("ogr-1");

        Assert.True((await Yetki.AuthorizeAsync(ogrenci, kayit, KayitIslemleri.Goruntule)).Succeeded);
        Assert.True((await Yetki.AuthorizeAsync(ogrenci, kayit, KayitIslemleri.OgrenciDuzenle)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(ogrenci, kayit, KayitIslemleri.Degerlendir)).Succeeded);
    }

    [Fact]
    public async Task OgrenciBaskasininKaydinaErisemez()
    {
        var ogrenci = Kullanici("ogr-1", Roller.Ogrenci);
        var kayit = new Kayit("ogr-2");

        Assert.False((await Yetki.AuthorizeAsync(ogrenci, kayit, KayitIslemleri.Goruntule)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(ogrenci, kayit, KayitIslemleri.OgrenciDuzenle)).Succeeded);
    }

    [Fact]
    public async Task RoluOlmayanKullaniciKimligiEslesseBileErisemez()
    {
        var rolsuz = Kullanici("ogr-1");
        Assert.False((await Yetki.AuthorizeAsync(rolsuz, new Kayit("ogr-1"), KayitIslemleri.Goruntule)).Succeeded);
    }

    [Theory]
    [InlineData(Roller.KomisyonUyesi)]
    [InlineData(Roller.KomisyonBaskani)]
    public async Task KomisyonGorurVeDegerlendirirAmaOgrenciYerineDuzenleyemez(string rol)
    {
        var uye = Kullanici("per-1", rol);
        var kayit = new Kayit("ogr-1");

        Assert.True((await Yetki.AuthorizeAsync(uye, kayit, KayitIslemleri.Goruntule)).Succeeded);
        Assert.True((await Yetki.AuthorizeAsync(uye, kayit, KayitIslemleri.Degerlendir)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(uye, kayit, KayitIslemleri.OgrenciDuzenle)).Succeeded);
    }

    [Fact]
    public async Task BolumBaskaniYalnizcaGorur()
    {
        var baskan = Kullanici("per-2", Roller.BolumBaskani);
        var kayit = new Kayit("ogr-1");

        Assert.True((await Yetki.AuthorizeAsync(baskan, kayit, KayitIslemleri.Goruntule)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(baskan, kayit, KayitIslemleri.Degerlendir)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(baskan, kayit, KayitIslemleri.OgrenciDuzenle)).Succeeded);
    }

    [Theory]
    [InlineData(Roller.KomisyonUyesi)]
    [InlineData(Roller.KomisyonBaskani)]
    [InlineData(Roller.BolumBaskani)]
    public async Task PersonelTaslakBasvuruyaErisemez(string rol)
    {
        var personel = Kullanici("per-1", rol);
        var taslak = new Kayit("ogr-1", GonderildiMi: false);

        Assert.False((await Yetki.AuthorizeAsync(personel, taslak, KayitIslemleri.Goruntule)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(personel, taslak, KayitIslemleri.Degerlendir)).Succeeded);
    }

    [Fact]
    public async Task OgrenciKendiTaslaginiGorurVeDuzenler()
    {
        var ogrenci = Kullanici("ogr-1", Roller.Ogrenci);
        var taslak = new Kayit("ogr-1", GonderildiMi: false);

        Assert.True((await Yetki.AuthorizeAsync(ogrenci, taslak, KayitIslemleri.Goruntule)).Succeeded);
        Assert.True((await Yetki.AuthorizeAsync(ogrenci, taslak, KayitIslemleri.OgrenciDuzenle)).Succeeded);
    }

    [Fact]
    public async Task SistemYoneticisininKayitIcerigineErisimiYok()
    {
        var yonetici = Kullanici("per-3", Roller.SistemYoneticisi);
        var kayit = new Kayit("ogr-1");

        Assert.False((await Yetki.AuthorizeAsync(yonetici, kayit, KayitIslemleri.Goruntule)).Succeeded);
        Assert.False((await Yetki.AuthorizeAsync(yonetici, kayit, KayitIslemleri.Degerlendir)).Succeeded);
    }
}
