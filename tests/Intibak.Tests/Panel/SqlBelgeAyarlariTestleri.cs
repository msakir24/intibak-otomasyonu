using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Intibak.Tests.Basvuru;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Ciktilar;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Panel;

[Collection("Intibak SQL Server")]
public sealed class SqlBelgeAyarlariTestleri
{
    [SqlServerFact]
    public async Task AyarlarYetkiOnizlemeSurumVeDenetimKaydiylaCalisir()
    {
        var ct = TestContext.Current.CancellationToken;
        using var app = new SqlBasvuruTestUygulamasi();
        using var istemci = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false, BaseAddress = new("https://localhost"),
        });
        await app.HazirlaAsync(ct);
        await using var kapsam = app.Services.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<IntibakDbContext>();
        var eski = await BelgeAyarlariServisi.KaydiOkuAsync(db, ct);
        var no = $"99{Random.Shared.Next(10000000, 99999999)}";
        var aktor = new Kullanici { Id = $"id-{no}", UserName = no, AdSoyad = "Sentetik Bölüm Başkanı" };
        db.Users.Add(aktor);
        await db.SaveChangesAsync(ct);

        try
        {
            var html = await AyarlariOku(Roller.BolumBaskani);
            Assert.Contains("data-belge-ayarlari", html);
            Assert.Contains("name=\"Uyeler[0].AdSoyad\"", html);
            Assert.Contains("Örnek verilerle", WebUtility.HtmlDecode(html));
            var alanlar = new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Deger(html, "__RequestVerificationToken"),
                ["Surum"] = Deger(html, "Surum"),
                ["Baslik"] = "Sentetik Başlık {YAZI_TARIHI}",
                ["Govde"] = "{GECIS_TURU}\r\n{GELEN_YAZILAR}",
                ["Imza"] = BelgeSablonu.BaskanDegiskeni,
                ["Ekler"] = "Ek: {EK_SAYISI} karar",
                ["Uyeler[0].Unvan"] = "Dr.", ["Uyeler[0].AdSoyad"] = "Sentetik Başkan",
                ["Uyeler[0].Baskan"] = "true", ["Uyeler[0].Eposta"] = "baskan@example.test",
            };
            Assert.NotEmpty(alanlar["__RequestVerificationToken"]);
            using (var yasak = await Gonder("Kaydet", Roller.KomisyonUyesi, alanlar))
                Assert.Equal(HttpStatusCode.Forbidden, yasak.StatusCode);
            using (var yasak = await Gonder("Onizle", Roller.KomisyonUyesi, alanlar))
                Assert.Equal(HttpStatusCode.Forbidden, yasak.StatusCode);
            using (var belirtecsiz = await Gonder("Kaydet", Roller.BolumBaskani, []))
                Assert.Equal(HttpStatusCode.BadRequest, belirtecsiz.StatusCode);

            using (var onizleme = await Gonder("Onizle", Roller.BolumBaskani, alanlar))
            {
                Assert.Equal(HttpStatusCode.OK, onizleme.StatusCode);
                using var json = JsonDocument.Parse(await onizleme.Content.ReadAsStringAsync(ct));
                Assert.Equal("Sentetik Başlık 10.09.2026", json.RootElement.GetProperty("baslik").GetString());
                Assert.Equal("Dr. Sentetik Başkan\nKomisyon Başkanı", json.RootElement.GetProperty("imza").GetString());
            }
            Assert.Equal(eski?.Icerik, (await BelgeAyarlariServisi.KaydiOkuAsync(db, ct))?.Icerik);

            var gecersiz = new Dictionary<string, string>(alanlar) { ["Govde"] = "{IZINSIZ_DEGISKEN}" };
            using (var sonuc = await Gonder("Onizle", Roller.BolumBaskani, gecersiz))
                Assert.Equal(HttpStatusCode.UnprocessableEntity, sonuc.StatusCode);
            using (var sonuc = await Gonder("Kaydet", Roller.BolumBaskani, gecersiz))
                Assert.Equal(HttpStatusCode.UnprocessableEntity, sonuc.StatusCode);

            using (var kayit = await Gonder("Kaydet", Roller.BolumBaskani, alanlar))
                Assert.Equal(HttpStatusCode.Redirect, kayit.StatusCode);
            var guncel = await BelgeAyarlariServisi.KaydiOkuAsync(db, ct);
            Assert.NotNull(guncel);
            Assert.Equal(8, guncel.Surum.Length);
            Assert.Equal("Sentetik Başkan", BelgeAyarlariServisi.IcerigiOku(guncel).Baskan?.AdSoyad);

            using (var cakisma = await Gonder("Kaydet", Roller.BolumBaskani, alanlar))
                Assert.Equal(HttpStatusCode.Conflict, cakisma.StatusCode);
            var saltOkunur = await AyarlariOku(Roller.KomisyonUyesi);
            Assert.Contains("Sentetik Başkan", WebUtility.HtmlDecode(saltOkunur));
            Assert.DoesNotContain("data-belge-ayarlari", saltOkunur);
            var kayitlar = await db.IslemKayitlari.Where(k => k.KullaniciId == aktor.Id && k.Tur == IslemTuru.BelgeAyarlariDegistirildi).ToListAsync(ct);
            Assert.Equal(Roller.BolumBaskani, Assert.Single(kayitlar).Rol);
        }
        finally
        {
            var mevcut = await db.BelgeAyarlari.SingleOrDefaultAsync(ct);
            if (mevcut != null)
            {
                if (eski == null) db.Remove(mevcut);
                else mevcut.Icerik = eski.Icerik;
                await db.SaveChangesAsync(ct);
            }
        }

        static string Deger(string html, string alan) => WebUtility.HtmlDecode(
            Regex.Match(html, $"name=\"{alan}\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);

        async Task<string> AyarlariOku(string rol)
        {
            using var istek = Istek(HttpMethod.Get, "", rol);
            using var yanit = await istemci.SendAsync(istek, ct);
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            return await yanit.Content.ReadAsStringAsync(ct);
        }

        async Task<HttpResponseMessage> Gonder(string eylem, string rol, Dictionary<string, string> alanlar)
        {
            using var istek = Istek(HttpMethod.Post, "/" + eylem, rol);
            istek.Content = new FormUrlEncodedContent(alanlar);
            return await istemci.SendAsync(istek, ct);
        }

        HttpRequestMessage Istek(HttpMethod yontem, string yol, string rol)
        {
            var istek = new HttpRequestMessage(yontem, "/Bolum/BelgeAyarlari" + yol);
            istek.Headers.Add(TestKimligi.NoBasligi, no);
            istek.Headers.Add(TestKimligi.RolBasligi, rol);
            return istek;
        }
    }
}
