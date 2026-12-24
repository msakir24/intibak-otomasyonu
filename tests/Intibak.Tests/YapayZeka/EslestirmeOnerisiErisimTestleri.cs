using System.Net;
using System.Text.RegularExpressions;
using Intibak.Tests.Kabul;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.YapayZeka;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.YapayZeka;

// Eşleştirme ekranındaki öneri ve not taslağı uçtan uca: gerçek giriş, politikalar, kayda dayalı yetki ve anti-forgery;
// veri bellekte, gömücü sahte, saat sabit.
public sealed class EslestirmeOnerisiErisimTestleri : IDisposable
{
    private const string Ayrinti = "/Bolum/Basvurular/Ayrinti/1";
    private const string Oner = "/Bolum/Basvurular/EslestirmeOner/1";
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    private readonly KabulUygulamasi _kok = new();
    private readonly MuafiyetBasvurusu _basvuru;

    public EslestirmeOnerisiErisimTestleri()
    {
        _basvuru = _kok.Panel.Basvurular.Single(b => b.Id == 1);
        _basvuru.SurumDamgasi = new byte[8];
        var mufredat = _basvuru.Mufredat!;
        mufredat.Dersler.Add(Ders(101, "SNT201", "SENTETİK PROGRAMLAMA", "diziler, döngüler", 4));
        mufredat.Dersler.Add(Ders(102, "SNT202", "SENTETİK DERS", "tarih, coğrafya", 8));
        mufredat.Dersler.Add(Ders(103, "SNT203", "OPTİK", null, 5));
        // Öğrencinin başarısız dersi talep dışıdır; önerisi de istenemez.
        _basvuru.TranskriptDersleri.Add(new TranskriptDersi { Id = 22, Kod = "SNT102", Ad = "Sentetik Kalınan", HarfNotu = HarfNotu.FF, Akts = 5, Sira = 2 });
    }

    public void Dispose() => _kok.Dispose();

    private static Ders Ders(int id, string kod, string ad, string? icerik, decimal akts) => new()
    {
        Id = id, Kod = kod, Ad = ad, Icerik = icerik, Tur = DersTuru.Zorunlu, Yariyil = 1, Akts = akts, Kredi = 3,
    };

    private async Task<HttpClient> GirisAsync(IMetinGomucu? gomucu, string no, string rol)
    {
        (await _kok.OturumAcAsync(no, rol)).Dispose(); // hesabı açar
        var uygulama = _kok.Uygulama.WithWebHostBuilder(b =>
        {
            if (gomucu is null) b.UseSetting(OnnxMetinGomucu.KlasorAnahtari, "Z:\\olmayan-klasor");
            else b.ConfigureTestServices(s => s.AddSingleton(gomucu));
        });
        var istemci = uygulama.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Redirect, (await BellekKimlikUygulamasi.GirisYapAsync(istemci, no)).StatusCode);
        return istemci;
    }

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    private static async Task<HttpResponseMessage> OnerAsync(HttpClient istemci, string adres, string? icerik, params int[] kaynaklar)
    {
        List<KeyValuePair<string, string>> alanlar =
        [
            new("__RequestVerificationToken", KabulUygulamasi.Belirtec(await istemci.GetStringAsync(Ayrinti, Iptal))),
            new("icerik", icerik ?? ""),
            .. kaynaklar.Select(k => new KeyValuePair<string, string>("kaynakIdleri", k.ToString())),
        ];
        return await istemci.PostAsync(adres, new FormUrlEncodedContent(alanlar), Iptal);
    }

    private static string OneriBolumu(string html)
    {
        var bas = html.IndexOf("<section class=\"pnl-oneri\"", StringComparison.Ordinal);
        return bas < 0 ? "" : html[bas..html.IndexOf("</section>", bas, StringComparison.Ordinal)];
    }

    private static List<string> SeciliSecenekler(string html, string alan)
    {
        var bas = html.IndexOf("id=\"yeni-eslestirme\"", StringComparison.Ordinal);
        var kutu = html.IndexOf($"name=\"{alan}\"", bas, StringComparison.Ordinal);
        return Regex.Matches(html[kutu..html.IndexOf("</select>", kutu, StringComparison.Ordinal)],
            "<option value=\"(\\d+)\" selected=\"selected\"").Select(m => m.Groups[1].Value).ToList();
    }

    [Theory]
    [InlineData("41001", Roller.KomisyonUyesi)]
    [InlineData("41002", Roller.KomisyonBaskani)]
    public async Task KomisyonaSiraVeKuralKontroluGosterilir_HicbirSeyKaydedilmez(string no, string rol)
    {
        using var istemci = await GirisAsync(new SahteMetinGomucu(), no, rol);

        using var yanit = await OnerAsync(istemci, Oner, null, 21);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.True(yanit.Headers.CacheControl?.NoStore);
        var html = await MetinAsync(yanit);
        var oneri = OneriBolumu(html);
        // En yakın ders kural uyarısı olsa da birinci sırada kalır; uyarı ayrı sütundadır.
        Assert.InRange(oneri.IndexOf("SNT202", StringComparison.Ordinal), 0, oneri.IndexOf("SNT201", StringComparison.Ordinal));
        Assert.Contains("AKTS farkı 3", oneri);
        Assert.Contains("Not ve AKTS kurallarında engel yok", oneri);
        Assert.Contains("Seçim ve karar komisyonundur.", oneri);
        Assert.DoesNotContain("%", oneri);
        Assert.DoesNotContain("puan", oneri, StringComparison.OrdinalIgnoreCase);

        // Otomatik atama yok: formda hiçbir şey seçili gelmez, kayıt ve durum değişmez.
        Assert.Empty(SeciliSecenekler(html, "KaynakIdleri"));
        Assert.Empty(SeciliSecenekler(html, "HedefIdleri"));
        Assert.Empty(_basvuru.Eslestirmeler);
        Assert.Equal(BasvuruDurumu.Yeni, _basvuru.Durum);
    }

    [Fact]
    public async Task IcerikYapistirilirsaSiralamaIceriktenYapilir_MetinSayfadaKalirGunlugeYazilmaz()
    {
        using var istemci = await GirisAsync(new SahteMetinGomucu(), "41003", Roller.KomisyonUyesi);

        using var yanit = await OnerAsync(istemci, Oner, "döngüler, diziler, gizli-ozgun-ifade-8264", 21);

        var oneri = OneriBolumu(await MetinAsync(yanit));
        Assert.InRange(oneri.IndexOf("SNT201 —", StringComparison.Ordinal), 0, oneri.IndexOf("SNT202 —", StringComparison.Ordinal));
        Assert.DoesNotContain("SNT203", oneri); // içeriği olmayan ders
        Assert.Contains("gizli-ozgun-ifade-8264</textarea>", oneri);
    }

    [Fact]
    public async Task FormdaSecBaglantisiYalnizcaFormuDoldurur()
    {
        using var istemci = await GirisAsync(new SahteMetinGomucu(), "41004", Roller.KomisyonUyesi);
        var oneri = OneriBolumu(await MetinAsync(await OnerAsync(istemci, Oner, null, 21)));
        Assert.Contains("href=\"/Bolum/Basvurular/Ayrinti/1?kaynak=21&hedef=101#yeni-eslestirme\"", oneri);

        var html = await MetinAsync(await istemci.GetAsync(Ayrinti + "?kaynak=21&hedef=101", Iptal));

        Assert.Equal(["21"], SeciliSecenekler(html, "KaynakIdleri"));
        Assert.Equal(["101"], SeciliSecenekler(html, "HedefIdleri"));
        Assert.Contains("henüz kaydedilmedi", html);
        Assert.Empty(_basvuru.Eslestirmeler);

        // Listede olmayan kimlikler yok sayılır.
        var gecersiz = await MetinAsync(await istemci.GetAsync(Ayrinti + "?kaynak=22&hedef=999", Iptal));
        Assert.Empty(SeciliSecenekler(gecersiz, "KaynakIdleri"));
        Assert.DoesNotContain("henüz kaydedilmedi", gecersiz);
    }

    [Fact]
    public async Task ModelYoksaSayfaCalisirVeElleEslestirmeAcikKalir()
    {
        using var istemci = await GirisAsync(null, "41005", Roller.KomisyonUyesi);

        using var yanit = await OnerAsync(istemci, Oner, null, 21);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var html = await MetinAsync(yanit);
        Assert.Contains("Öneri şu anda hesaplanamıyor. Eşleştirmeyi aşağıdan elle yapabilirsiniz.", html);
        Assert.Contains("Yeni eşleştirme ekle", html);
        Assert.Contains("/Bolum/Basvurular/EslestirmeKaydet/1", html);
    }

    [Fact]
    public async Task GecersizIstekModeleGonderilmez()
    {
        var gomucu = new SahteMetinGomucu();
        using var istemci = await GirisAsync(gomucu, "41006", Roller.KomisyonUyesi);

        Assert.Contains("en az bir transkript dersi seçin", await MetinAsync(await OnerAsync(istemci, Oner, null)));
        Assert.Contains("en az bir transkript dersi seçin", await MetinAsync(await OnerAsync(istemci, Oner, null, 22, 999)));
        Assert.Contains("Ders içeriğinde konu bulunamadı.", await MetinAsync(await OnerAsync(istemci, Oner, "12, 34", 21)));
        Assert.Contains("Metin en fazla 20000 karakter olabilir.",
            await MetinAsync(await OnerAsync(istemci, Oner, new string('a', IcerikKarsilastirmaServisi.EnFazlaMetinUzunlugu + 1), 21)));
        using var belirtecsiz = await istemci.PostAsync(Oner, new FormUrlEncodedContent([new("kaynakIdleri", "21")]), Iptal);
        Assert.Equal(HttpStatusCode.BadRequest, belirtecsiz.StatusCode);
        Assert.Equal(0, gomucu.ToplamCagri);
    }

    [Theory]
    [InlineData("/Bolum/Basvurular/EslestirmeOner/2")]  // taslak
    [InlineData("/Bolum/Basvurular/EslestirmeOner/3")]  // arşiv dönemi
    [InlineData("/Bolum/Basvurular/EslestirmeOner/99")]
    public async Task TaslakArsivVeOlmayanBasvuruBulunamaz(string adres)
    {
        var gomucu = new SahteMetinGomucu();
        using var istemci = await GirisAsync(gomucu, "41007", Roller.KomisyonBaskani);

        using var yanit = await OnerAsync(istemci, adres, null, 21);

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        Assert.Equal(0, gomucu.ToplamCagri);
    }

    [Fact]
    public async Task KararHazirsaOneriVerilmez()
    {
        var gomucu = new SahteMetinGomucu();
        using var istemci = await GirisAsync(gomucu, "41008", Roller.KomisyonUyesi);
        _basvuru.Durum = BasvuruDurumu.KararHazir;

        Assert.Equal("", OneriBolumu(await istemci.GetStringAsync(Ayrinti, Iptal)));
        using var yanit = await istemci.PostAsync(Oner, new FormUrlEncodedContent([
            new("__RequestVerificationToken", KabulUygulamasi.Belirtec(await istemci.GetStringAsync(Ayrinti, Iptal))),
            new("kaynakIdleri", "21")]), Iptal);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.Equal(0, gomucu.ToplamCagri);
    }

    [Theory]
    [InlineData("41009", Roller.BolumBaskani)]
    [InlineData("41010", Roller.SistemYoneticisi)]
    [InlineData("100000251", Roller.Ogrenci)]
    public async Task KomisyonDisindakiRollerOneriIsteyemez(string no, string rol)
    {
        var gomucu = new SahteMetinGomucu();
        using var istemci = await GirisAsync(gomucu, no, rol);

        using var yanit = await istemci.PostAsync(Oner, new FormUrlEncodedContent([]), Iptal);

        Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
        Assert.Contains("/Hesap/ErisimEngellendi", yanit.Headers.Location!.OriginalString);
        Assert.Equal(0, gomucu.ToplamCagri);
        if (rol == Roller.BolumBaskani)
            Assert.Equal("", OneriBolumu(await istemci.GetStringAsync(Ayrinti, Iptal)));
    }

    [Fact]
    public async Task NotTaslagiKutuyuDoldurur_KayitliNotDegismez()
    {
        using var istemci = await GirisAsync(new SahteMetinGomucu(), "41011", Roller.KomisyonUyesi);
        Assert.DoesNotContain("gerekçe taslağı", await MetinAsync(await istemci.GetAsync(Ayrinti, Iptal))); // karar yok

        var ders = _basvuru.TranskriptDersleri.First();
        _basvuru.KomisyonNotu = "Kayıtlı not.";
        _basvuru.Eslestirmeler.Add(new Eslestirme
        {
            Id = 1, BasvuruId = 1, Sira = 1, Karar = MuafiyetKarari.MuafDegil,
            Kaynaklar = [new EslestirmeKaynagi { TranskriptDersiId = ders.Id, TranskriptDersi = ders }],
        });
        Assert.Contains("Kararlardan gerekçe taslağı hazırla", await MetinAsync(await istemci.GetAsync(Ayrinti, Iptal)));

        var html = await MetinAsync(await istemci.GetAsync(Ayrinti + "?notTaslagi=true", Iptal));

        Assert.Contains("Kayıtlı not.\n\nSNT101: Muaf değil; müfredatta karşılığı bulunmadı.</textarea>", html.ReplaceLineEndings("\n"));
        Assert.Contains("henüz kaydedilmedi. Kontrol edip düzenleyin.", html);
        Assert.Equal("Kayıtlı not.", _basvuru.KomisyonNotu);
    }

    [Fact]
    public void OneriVeOzetVeritabaninaVeKararServisineBagliDegildir()
    {
        Type[] yasak = [typeof(IntibakDbContext), typeof(KomisyonDegerlendirmeServisi), typeof(KomisyonIslemi)];

        foreach (var tur in new[] { typeof(IcerikKarsilastirmaServisi), typeof(EslestirmeOnerisi), typeof(BasvuruOzeti) })
        {
            var girdiler = tur.GetConstructors().SelectMany(k => k.GetParameters())
                .Concat(tur.GetMethods().SelectMany(m => m.GetParameters()));
            Assert.DoesNotContain(girdiler, p => yasak.Contains(p.ParameterType));
        }
    }
}
