using System.Net;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Hesap;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static Intibak.Tests.Basvuru.SqlServerOgrenciKayitTestleri;

namespace Intibak.Tests.Basvuru;

[Collection("Intibak SQL Server")]
public sealed class SqlServerSifreYenilemeTestleri
{
    [SqlServerFact]
    public async Task DogrulanmisHesapTekKullanimlikBaglantiIleParolaYeniler()
    {
        using var uygulama = new SqlBasvuruTestUygulamasi();
        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var iptal = TestContext.Current.CancellationToken;
        await uygulama.HazirlaAsync(iptal);
        await using var kapsam = uygulama.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        var eskiParola = BellekKimlikUygulamasi.TestParolasi;
        const string yeniParola = "Yeni-Sentetik-Parola-2026!";
        var numara = $"93{Random.Shared.Next(10000000, 99999999)}";
        var ogrenci = await OgrenciOlusturAsync(numara, true);
        var onaysiz = await OgrenciOlusturAsync("94" + numara[2..], false);
        var oncekiDamga = ogrenci.SecurityStamp;

        const string istekYolu = "/Hesap/SifremiUnuttum";
        var istekFormu = await istemci.GetStringAsync(istekYolu, iptal);
        var bilinmeyen = await GonderAsync(istekYolu, istekFormu, new() { ["Eposta"] = $"yok-{numara}@ogrenci.example.test" });
        var onaysizYanit = await GonderAsync(istekYolu, istekFormu, new() { ["Eposta"] = onaysiz.Email! });
        Assert.Equal(bilinmeyen, onaysizYanit);
        Assert.Empty(uygulama.KayitPostasi.Iletiler);
        var onayliYanit = await GonderAsync(istekYolu, istekFormu, new() { ["Eposta"] = ogrenci.Email! });
        Assert.Equal(bilinmeyen, onayliYanit);
        Assert.Contains("E-postanızı kontrol edin", WebUtility.HtmlDecode(onayliYanit));

        var ileti = Assert.Single(uygulama.KayitPostasi.Iletiler);
        Assert.Equal(HesapPostaTuru.ParolaYenileme, ileti.Tur);
        Assert.Equal(ogrenci.Email, ileti.Alici);
        Assert.Equal("https://localhost", ileti.Baglanti.GetLeftPart(UriPartial.Authority));
        var sorgu = QueryHelpers.ParseQuery(ileti.Baglanti.Query);
        Assert.Equal(ogrenci.Id, sorgu["id"].ToString());
        var kod = sorgu["kod"].ToString();

        using var parolaSayfasi = await istemci.GetAsync(ileti.Baglanti.PathAndQuery, iptal);
        Assert.Equal(HttpStatusCode.OK, parolaSayfasi.StatusCode);
        Assert.True(parolaSayfasi.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Assert.Single(parolaSayfasi.Headers.GetValues("Referrer-Policy")));
        var parolaFormu = await parolaSayfasi.Content.ReadAsStringAsync(iptal);
        Assert.Equal(kod, Alan(parolaFormu, "Kod"));

        const string yenilemeYolu = "/Hesap/SifreYenile";
        var yanlisHesap = await GonderAsync(yenilemeYolu, parolaFormu, Degerler(onaysiz.Id, kod));
        Assert.Contains("Bağlantı kullanılamıyor", WebUtility.HtmlDecode(yanlisHesap));

        // Gerçek Identity token'ının geçerlilik penceresini yalnızca bu test sunucusunda geçmişe al.
        var tokenAyarlari = kapsam.ServiceProvider.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;
        var sure = tokenAyarlari.TokenLifespan;
        try
        {
            tokenAyarlari.TokenLifespan = TimeSpan.FromMinutes(-1);
            var gecmis = await GonderAsync(yenilemeYolu, parolaFormu, Degerler(ogrenci.Id, kod));
            Assert.Contains("Bağlantı kullanılamıyor", WebUtility.HtmlDecode(gecmis));
        }
        finally { tokenAyarlari.TokenLifespan = sure; }
        Assert.Equal(oncekiDamga, await db.Users.Where(u => u.Id == ogrenci.Id).Select(u => u.SecurityStamp).SingleAsync(iptal));

        var sonuc = await GonderAsync(yenilemeYolu, parolaFormu, Degerler(ogrenci.Id, kod));
        Assert.Contains("Şifreniz yenilendi", WebUtility.HtmlDecode(sonuc));
        var tekrar = await GonderAsync(yenilemeYolu, parolaFormu, Degerler(ogrenci.Id, kod));
        Assert.Contains("Bağlantı kullanılamıyor", WebUtility.HtmlDecode(tekrar));
        Assert.NotEqual(oncekiDamga, await db.Users.Where(u => u.Id == ogrenci.Id).Select(u => u.SecurityStamp).SingleAsync(iptal));

        var kayit = await db.IslemKayitlari.AsNoTracking().SingleAsync(i => i.KullaniciId == ogrenci.Id
            && i.Tur == IslemTuru.ParolaYenilendi, iptal);
        Assert.DoesNotContain(yeniParola, kayit.Ayrinti);
        Assert.DoesNotContain(kod, kayit.Ayrinti);

        using var eskiGiris = await BellekKimlikUygulamasi.GirisYapAsync(istemci, numara, eskiParola);
        Assert.Equal(HttpStatusCode.OK, eskiGiris.StatusCode);
        using var yeniGiris = await BellekKimlikUygulamasi.GirisYapAsync(istemci, numara, yeniParola);
        Assert.Equal(HttpStatusCode.Redirect, yeniGiris.StatusCode);
        Assert.Equal("/Ogrenci", yeniGiris.Headers.Location?.OriginalString);

        Dictionary<string, string> Degerler(string id, string belirtec) =>
            new() { ["Id"] = id, ["Kod"] = belirtec, ["Sifre"] = yeniParola, ["SifreTekrari"] = yeniParola };

        async Task<Kullanici> OgrenciOlusturAsync(string no, bool onay)
        {
            var kullanici = new Kullanici
            {
                UserName = no, Email = $"{no}@ogrenci.example.test", EmailConfirmed = onay, AdSoyad = "Sentetik Öğrenci",
            };
            Assert.True((await kullanicilar.CreateAsync(kullanici, eskiParola)).Succeeded);
            Assert.True((await kullanicilar.AddToRoleAsync(kullanici, Roller.Ogrenci)).Succeeded);
            return kullanici;
        }

        async Task<string> GonderAsync(string yol, string html, Dictionary<string, string> degerler)
        {
            degerler["__RequestVerificationToken"] = Alan(html, "__RequestVerificationToken");
            using var form = new FormUrlEncodedContent(degerler);
            using var yanit = await istemci.PostAsync(yol, form, iptal);
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            return await yanit.Content.ReadAsStringAsync(iptal);
        }
    }
}
