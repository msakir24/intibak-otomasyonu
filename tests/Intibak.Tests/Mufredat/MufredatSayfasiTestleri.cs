using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.MufredatAktarimi;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Intibak.Tests.Mufredat;

/// <summary>
/// Öğrenci müfredat sayfasının modeli. Gerçek müfredat dosyaları doğrulanıp aktarımdaki gibi varlıklara çevrilir ve sayfa
/// modeli bunlardan kurulur; veritabanı kullanılmaz (sayfa servisi aynı oluşturucuyu veritabanından yüklenen varlıklarla çağırır).
/// </summary>
public class MufredatSayfasiTestleri
{
    private static readonly Dictionary<int, string> Diller = new() { [1] = "Türkçe", [2] = "İngilizce" };
    private static readonly Dictionary<int, string> HavuzTurleri = new() { [1] = "Teknik", [2] = "Sosyal" };

    private static readonly Lazy<Intibak.Web.Domain.Mufredat> Varliklar = new(() =>
    {
        var bildirimler = new AktarimBildirimleri();
        var dosya = CsvOkuyucu.KlasorOku(Path.Combine(AppContext.BaseDirectory, "MufredatVerisi", "BilgisayarMuhendisligi-NO-2026"));
        var dogrulanmis = SatirDogrulayici.Dogrula(YapiDogrulayici.Dogrula(dosya, bildirimler)!,
            new MufredatReferanslari([new("Türkçe", 1), new("İngilizce", 2)], [new("Teknik", 1), new("Sosyal", 2)]), bildirimler)!;
        var m = MufredatEslestirici.Varliklar(dogrulanmis, DateTime.UtcNow);
        var id = 1;
        foreach (var d in m.Dersler) d.Id = id++; // veritabanındaki gibi her dersin kimliği olsun
        return m;
    });

    private static MufredatViewModel Model() => MufredatGorunumu.Olustur(Varliklar.Value, Diller, HavuzTurleri);

    private static IEnumerable<MufredatDersiSatiri> TumSatirlar(MufredatViewModel m) =>
        m.Yariyillar.SelectMany(y => y.Dersler.Concat(y.Havuzlar.SelectMany(h => h.Dersler)));

    [Fact]
    public void SekizYariyilinTamamiGelir()
    {
        Assert.Equal(Enumerable.Range(1, 8).Select(y => (byte)y), Model().Yariyillar.Select(y => y.Yariyil));
    }

    [Fact]
    public void Yuz18DersHerBiriBirKezVeDogruYariyildaGorunur()
    {
        var m = Model();
        var satirlar = TumSatirlar(m).ToList();

        Assert.Equal(118, m.DersSayisi);
        Assert.Equal(118, satirlar.Count);
        Assert.Equal(118, satirlar.Select(s => s.Kod).Distinct().Count());
        Assert.Equal([8, 8, 7, 6, 4, 5, 4, 3], m.Yariyillar.Select(y => y.Dersler.Count));

        var yariyil = Varliklar.Value.Dersler.ToDictionary(d => d.Kod, d => d.Yariyil);
        Assert.All(m.Yariyillar, y => Assert.All(y.Dersler.Concat(y.Havuzlar.SelectMany(h => h.Dersler)),
            d => Assert.Equal(y.Yariyil, yariyil[d.Kod])));
    }

    [Fact]
    public void KodVeAdGosterilir()
    {
        var ilk = Model().Yariyillar[0].Dersler[0];
        Assert.Equal(("3301151", "MATEMATİK-1"), (ilk.Kod, ilk.Ad));
    }

    [Fact]
    public void YerelKrediVeAktsAyriGosterilir()
    {
        var satirlar = TumSatirlar(Model()).ToDictionary(s => s.Kod);
        Assert.Equal((3.5m, 6m), (satirlar["3301152"].Kredi, satirlar["3301152"].Akts));
        Assert.Equal((1m, 6m), (satirlar["3301654"].Kredi, satirlar["3301654"].Akts));
        Assert.Equal((12.5m, 20m), (satirlar["3301851"].Kredi, satirlar["3301851"].Akts));
        Assert.Equal(((byte?)5, (byte?)15), (satirlar["3301851"].TeorikSaat, satirlar["3301851"].UygulamaSaat));
    }

    [Fact]
    public void ZorunluOrtakZorunluVeSecmeliAyirtEdilir()
    {
        var satirlar = TumSatirlar(Model()).ToList();
        Assert.Equal(39, satirlar.Count(s => s.TurAdi == "Zorunlu"));
        Assert.Equal(6, satirlar.Count(s => s.TurAdi == "Ortak zorunlu"));
        Assert.Equal(73, satirlar.Count(s => s.TurAdi == "Seçmeli"));
        // Seçmeli dersler yarıyıl tablosunda değil, havuzlarında gösterilir.
        Assert.All(Model().Yariyillar.SelectMany(y => y.Dersler), d => Assert.NotEqual(DersTuru.Secmeli, d.Tur));
    }

    [Fact]
    public void HerYariyil30AktsVeToplamlarDogru()
    {
        var m = Model();
        Assert.All(m.Yariyillar, y => Assert.Equal(30m, y.Akts));
        Assert.Equal([21.5m, 22m, 23.5m, 22.5m, 22.5m, 20.5m, 21m, 14.5m], m.Yariyillar.Select(y => y.Kredi));
        Assert.Equal((168m, 240m), (m.ToplamKredi, m.ToplamAkts));
    }

    [Fact]
    public void BesHavuzVeSecimKurallariDogruYariyildaGosterilir()
    {
        var m = Model();
        var havuzlar = m.Yariyillar.SelectMany(y => y.Havuzlar.Select(h => (y.Yariyil, h))).ToList();

        Assert.Equal(
            [(4, "SOS-4", "Sosyal", 13, 1), (5, "TEK-5", "Teknik", 18, 3), (6, "TEK-6", "Teknik", 15, 2), (7, "TEK-7", "Teknik", 19, 3), (7, "SOS-7", "Sosyal", 8, 1)],
            havuzlar.Select(x => ((int)x.Yariyil, x.h.Kod, x.h.Tur, x.h.Dersler.Count, x.h.SecimSayisi)));

        // Kodsuz yuva bir ders değildir; yarıyıl tablosunda yuva satırı olarak toplama girer.
        var yuva = Assert.Single(m.Yariyillar[4].Yuvalar);
        Assert.Equal(("TEK-5", 3, 9m, 12m), (yuva.HavuzKodu, yuva.SecimSayisi, yuva.ToplamKredi, yuva.ToplamAkts));
        Assert.Equal(["TEK-7", "SOS-7"], m.Yariyillar[6].Yuvalar.Select(y => y.HavuzKodu));
        Assert.Empty(m.Yariyillar[0].Yuvalar);
    }

    [Fact]
    public void MeslekiIngilizceAltinciYariyilinZorunluDersidir()
    {
        var ders = Assert.Single(Model().Yariyillar[5].Dersler, d => d.Kod == "3301669");
        Assert.Equal("Zorunlu", ders.TurAdi);
    }

    [Fact]
    public void EksikIcerikAcikcaBelirtilir()
    {
        var m = Model();
        Assert.Equal(118, m.IcerigiOlmayanDersSayisi);
        Assert.All(TumSatirlar(m), s => Assert.False(s.IcerikVar));

        Assert.Equal("Henüz eklenmedi", MufredatGorunumu.IcerikDurumuAdi(IcerikDurumu.Alinmadi));
        Assert.Equal("Kaynakta yok", MufredatGorunumu.IcerikDurumuAdi(IcerikDurumu.Yok));
        Assert.Equal("İçerik (eksik)", MufredatGorunumu.IcerikDurumuAdi(IcerikDurumu.Eksik));
        Assert.Equal("İçerik", MufredatGorunumu.IcerikDurumuAdi(IcerikDurumu.Mevcut));
    }

    [Theory]
    [InlineData(IcerikDurumu.Mevcut, true)]
    [InlineData(IcerikDurumu.Eksik, true)]
    [InlineData(IcerikDurumu.Yok, false)]
    [InlineData(IcerikDurumu.Alinmadi, false)]
    public void IcerikBaglantisiYalnizcaIcerikVarsaAcilir(IcerikDurumu durum, bool beklenen)
    {
        var satir = MufredatGorunumu.Satir(new Ders { Kod = "TST", Ad = "Sentetik", OgretimDiliId = 1, IcerikDurumu = durum }, Diller);
        Assert.Equal(beklenen, satir.IcerikVar);
    }

    [Fact]
    public void GecerliOlmayanMufredatSayfadaBelirtilir()
    {
        Assert.False(Model().Gecerli);
    }

    [Fact]
    public void KaynakFarklariOgrenciModelindeYer_Almaz()
    {
        Assert.NotEmpty(Varliklar.Value.Dersler.SelectMany(d => d.KaynakFarklari)); // veride var
        Type[] modeller = [typeof(MufredatViewModel), typeof(YariyilGorunumu), typeof(MufredatDersiSatiri),
            typeof(HavuzGorunumu), typeof(SecmeliYuvaSatiri), typeof(MufredatDersViewModel)];
        Assert.All(modeller.SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)),
            p => Assert.DoesNotContain("Fark", p.Name, StringComparison.Ordinal));
    }
}

/// <summary>Müfredat sayfalarına erişim ve sayfa stilinin tema kuralları.</summary>
public class MufredatErisimTestleri(TestUygulamasi oturumsuz, KimlikliTestUygulamasi kimlikli)
    : IClassFixture<TestUygulamasi>, IClassFixture<KimlikliTestUygulamasi>
{
    [Theory]
    [InlineData("/Ogrenci/Mufredat")]
    [InlineData("/Ogrenci/Mufredat/Ders/1")]
    public async Task OturumsuzKullaniciGiriseYonlendirilir(string adres)
    {
        var yanit = await oturumsuz.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false })
            .GetAsync(adres, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.StartsWith("/Hesap/Giris", yanit.Headers.Location!.PathAndQuery);
    }

    [Theory]
    [InlineData(Roller.KomisyonUyesi)]
    [InlineData(Roller.SistemYoneticisi)]
    public async Task OgrenciOlmayanRolMufredatSayfasinaErisemez(string rol)
    {
        using var istek = new HttpRequestMessage(HttpMethod.Get, "/Ogrenci/Mufredat");
        istek.Headers.Add(TestKimligi.NoBasligi, "99001");
        istek.Headers.Add(TestKimligi.RolBasligi, rol);

        var yanit = await kimlikli.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false })
            .SendAsync(istek, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, yanit.StatusCode); // veritabanına gitmeden yetkilendirmede durur
    }

    // Kaynak dosyalar test projesi tarafından çıktıya kopyalanır (Intibak.Tests.csproj, "Kaynak" klasörü).
    private static string KaynakDosyasi(string ad) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Kaynak", ad));

    [Fact]
    public void SayfaStiliYalnizcaTemaBelirteclerininiKullanir()
    {
        var css = KaynakDosyasi("mufredat.css");

        // Sabit renk kodu yok: açık (beyaz) ve koyu (antrasit) tema tokens.css'teki belirteçlerden gelir.
        Assert.DoesNotMatch(new Regex(@"#[0-9a-fA-F]{3,8}\b"), css);
        Assert.DoesNotMatch(new Regex(@"\b(rgb|rgba|hsl|hsla)\("), css);
        Assert.DoesNotContain("data-theme", css); // tema değişimi yalnızca belirteçlerle; sayfa kendi tema kuralı yazmaz
        Assert.Contains("var(--zemin-2)", css);
        Assert.Contains("var(--lacivert)", css);
    }

    [Fact]
    public void SayfaOgrenciDuzeniniVeTemaBetiginiKullanir()
    {
        var sayfa = KaynakDosyasi("Mufredat-Index.cshtml");
        var duzen = KaynakDosyasi("Ogrenci-_ViewStart.cshtml");

        Assert.DoesNotContain("Layout =", sayfa); // öğrenci düzeni (headbar, tema düğmesi, tema betiği) kullanılır
        Assert.Contains("_OgrenciLayout", duzen);
        Assert.Contains("css/pages/mufredat.css", sayfa);
    }
}
