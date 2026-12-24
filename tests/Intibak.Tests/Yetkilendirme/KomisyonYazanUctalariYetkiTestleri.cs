using System.Net;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Domain;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Intibak.Tests.Yetkilendirme;

public sealed class KomisyonYazanUctalariYetkiTestleri(KimlikliTestUygulamasi uygulama)
    : IClassFixture<KimlikliTestUygulamasi>
{
    public static IEnumerable<object[]> YazanEylemlerVeYetkisizRoller()
    {
        var eylemler = new[] { "EslestirmeKaydet", "EslestirmeSil", "KararGir", "KomisyonNotuKaydet", "KarariTamamla", "KarariYenidenAc" };
        var roller = new[] { Roller.Ogrenci, Roller.BolumBaskani, Roller.SistemYoneticisi };
        return eylemler.SelectMany(eylem => roller.Select(rol => new object[] { eylem, rol }));
    }

    public static IEnumerable<object[]> YazanEylemlerVeKomisyonRolleri()
    {
        var eylemler = new[] { "EslestirmeKaydet", "EslestirmeSil", "KararGir", "KomisyonNotuKaydet", "KarariTamamla", "KarariYenidenAc" };
        var roller = new[] { Roller.KomisyonUyesi, Roller.KomisyonBaskani };
        return eylemler.SelectMany(eylem => roller.Select(rol => new object[] { eylem, rol }));
    }

    [Theory]
    [InlineData(Roller.Ogrenci)]
    [InlineData(Roller.BolumBaskani)]
    [InlineData(Roller.SistemYoneticisi)]
    public async Task EslesmeYazmaYalnizcaKomisyonUyesiVeyaBaskaniIcinAciktir(string rol)
    {
        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var istek = new HttpRequestMessage(HttpMethod.Post, "/Bolum/Basvurular/EslestirmeKaydet/1");
        istek.Headers.Add(TestKimligi.NoBasligi, "999900010");
        istek.Headers.Add(TestKimligi.RolBasligi, rol);

        var yanit = await istemci.SendAsync(istek, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, yanit.StatusCode);
    }

    [Theory]
    [InlineData(Roller.KomisyonUyesi)]
    [InlineData(Roller.KomisyonBaskani)]
    public async Task KomisyonUyeleriYazanEylemeUlasirVeAntiForgeryIleKorunur(string rol)
    {
        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var istek = new HttpRequestMessage(HttpMethod.Post, "/Bolum/Basvurular/EslestirmeKaydet/1")
        {
            Content = new FormUrlEncodedContent([]),
        };
        istek.Headers.Add(TestKimligi.NoBasligi, "999900011");
        istek.Headers.Add(TestKimligi.RolBasligi, rol);

        var yanit = await istemci.SendAsync(istek, TestContext.Current.CancellationToken);

        // Yetki politikası geçer; global anti-forgery filtresi, doğrulama belirteci olmayan POST'u reddeder.
        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
    }

    [Theory]
    [MemberData(nameof(YazanEylemlerVeYetkisizRoller))]
    public async Task HerYazanEylemKomisyonDisiRollereKapali(string eylem, string rol)
    {
        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var istek = new HttpRequestMessage(HttpMethod.Post, $"/Bolum/Basvurular/{eylem}/1");
        istek.Headers.Add(TestKimligi.NoBasligi, "999900010");
        istek.Headers.Add(TestKimligi.RolBasligi, rol);

        var yanit = await istemci.SendAsync(istek, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, yanit.StatusCode);
    }

    [Theory]
    [MemberData(nameof(YazanEylemlerVeKomisyonRolleri))]
    public async Task HerKomisyonYazanEylemiAntiForgeryIleKorunur(string eylem, string rol)
    {
        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var istek = new HttpRequestMessage(HttpMethod.Post, $"/Bolum/Basvurular/{eylem}/1")
        {
            Content = new FormUrlEncodedContent([]),
        };
        istek.Headers.Add(TestKimligi.NoBasligi, "999900011");
        istek.Headers.Add(TestKimligi.RolBasligi, rol);

        var yanit = await istemci.SendAsync(istek, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
    }
}
