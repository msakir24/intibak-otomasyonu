using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Hesap;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Basvuru;

internal sealed class SahteHesapPostasi : IHesapPostasi
{
    public ConcurrentQueue<(string Alici, Uri Baglanti, HesapPostaTuru Tur)> Iletiler { get; } = new();
    public bool Hazir => true;

    public Task GonderAsync(string alici, Uri baglanti, HesapPostaTuru tur)
    {
        Iletiler.Enqueue((alici, baglanti, tur));
        return Task.CompletedTask;
    }
}

[CollectionDefinition("Intibak SQL Server")]
public sealed class IntibakSqlServerKoleksiyonu;

[Collection("Intibak SQL Server")]
public sealed class SqlServerOgrenciKayitTestleri
{
    [SqlServerFact]
    public async Task YalnizcaListedekiOgrenciGecerliBaglantiylaBirKezHesapAcabilir()
    {
        using var uygulama = new SqlBasvuruTestUygulamasi();
        using var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var iptal = TestContext.Current.CancellationToken;
        await uygulama.HazirlaAsync(iptal);

        var no = $"95{Random.Shared.Next(10000000, 99999999)}";
        var eposta = $"{no}@ogrenci.example.test";
        var listeDisi = $"yok-{no}@ogrenci.example.test";
        await using var kapsam = uygulama.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        db.KaydaUygunOgrenciler.Add(new KaydaUygunOgrenci
        {
            OgrenciNo = no, AdSoyad = "Sentetik Kayıt Öğrencisi", Eposta = eposta,
        });
        await db.SaveChangesAsync(iptal);

        const string kayitAdresi = "/OgrenciKayit/Index";
        var kayit = await istemci.GetStringAsync(kayitAdresi, iptal);
        var disari = await GonderAsync(kayitAdresi, kayit, new() { ["Eposta"] = listeDisi });
        Assert.Empty(uygulama.KayitPostasi.Iletiler);
        var iceride = await GonderAsync(kayitAdresi, kayit, new() { ["Eposta"] = eposta });
        Assert.Equal(disari, iceride);
        var ileti = Assert.Single(uygulama.KayitPostasi.Iletiler);
        Assert.Equal(eposta, ileti.Alici);
        Assert.Equal("https://localhost", ileti.Baglanti.GetLeftPart(UriPartial.Authority));
        Assert.False(await db.Users.AnyAsync(u => u.UserName == no || u.Email == listeDisi, iptal));

        var kod = QueryHelpers.ParseQuery(ileti.Baglanti.Query)["kod"].ToString();
        Assert.NotEmpty(kod);
        var koruyucu = kapsam.ServiceProvider.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("Intibak.OgrenciKaydi.v1").ToTimeLimitedDataProtector();
        var gecmisKod = koruyucu.Protect(koruyucu.Unprotect(kod), DateTimeOffset.UtcNow.AddMinutes(-1));
        var gecmisAdres = QueryHelpers.AddQueryString("/OgrenciKayit/Dogrula", "kod", gecmisKod);
        Assert.Contains("Bağlantı kullanılamıyor", WebUtility.HtmlDecode(await istemci.GetStringAsync(gecmisAdres, iptal)));

        using var dogrulama = await istemci.GetAsync(ileti.Baglanti.PathAndQuery, iptal);
        Assert.Equal(HttpStatusCode.OK, dogrulama.StatusCode);
        Assert.True(dogrulama.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Assert.Single(dogrulama.Headers.GetValues("Referrer-Policy")));
        var parolaFormu = await dogrulama.Content.ReadAsStringAsync(iptal);
        Assert.Equal(kod, Alan(parolaFormu, "Kod"));

        var parola = BellekKimlikUygulamasi.TestParolasi;
        Dictionary<string, string> ParolaDegerleri(string belirtec) =>
            new() { ["Kod"] = belirtec, ["Sifre"] = parola, ["SifreTekrari"] = parola };

        var gecersiz = await GonderAsync("/OgrenciKayit/Dogrula", parolaFormu, ParolaDegerleri(gecmisKod));
        Assert.Contains("Bağlantı kullanılamıyor", WebUtility.HtmlDecode(gecersiz));
        Assert.False(await db.Users.AnyAsync(u => u.UserName == no, iptal));

        var tamam = await GonderAsync("/OgrenciKayit/Dogrula", parolaFormu, ParolaDegerleri(kod));
        Assert.Contains("Hesabınız oluşturuldu", WebUtility.HtmlDecode(tamam));
        var tekrar = await GonderAsync("/OgrenciKayit/Dogrula", parolaFormu, ParolaDegerleri(kod));
        Assert.Contains("Bağlantı kullanılamıyor", WebUtility.HtmlDecode(tekrar));
        var eskiSayfa = await istemci.GetStringAsync(ileti.Baglanti.PathAndQuery, iptal);
        Assert.Contains("Bağlantı kullanılamıyor", WebUtility.HtmlDecode(eskiSayfa));
        var tekrarIstek = await GonderAsync(kayitAdresi, kayit, new() { ["Eposta"] = eposta });
        Assert.Equal(disari, tekrarIstek);
        Assert.Single(uygulama.KayitPostasi.Iletiler);

        var hesap = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == no, iptal);
        Assert.Equal(eposta, hesap.Email);
        Assert.True(hesap.EmailConfirmed);
        Assert.Equal("Sentetik Kayıt Öğrencisi", hesap.AdSoyad);
        var roller = await kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>().GetRolesAsync(hesap);
        Assert.Equal([Roller.Ogrenci], roller);
        Assert.Equal(1, await db.IslemKayitlari.CountAsync(k => k.KullaniciId == hesap.Id
            && k.Tur == IslemTuru.OgrenciHesabiOlusturuldu, iptal));

        using var giris = await BellekKimlikUygulamasi.GirisYapAsync(istemci, no, parola);
        Assert.Equal(HttpStatusCode.Redirect, giris.StatusCode);
        Assert.Equal("/Ogrenci", giris.Headers.Location?.OriginalString);

        async Task<string> GonderAsync(string adres, string html, Dictionary<string, string> alanlar)
        {
            alanlar["__RequestVerificationToken"] = Alan(html, "__RequestVerificationToken");
            using var icerik = new FormUrlEncodedContent(alanlar);
            using var yanit = await istemci.PostAsync(adres, icerik, iptal);
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            return await yanit.Content.ReadAsStringAsync(iptal);
        }
    }

    internal static string Alan(string html, string ad)
    {
        var deger = Regex.Match(html, $"""<input\b[^>]*\bname="{Regex.Escape(ad)}"[^>]*\bvalue="([^"]+)"[^>]*>""");
        Assert.True(deger.Success, $"{ad} form alanı bulunamadı.");
        return WebUtility.HtmlDecode(deger.Groups[1].Value);
    }
}
