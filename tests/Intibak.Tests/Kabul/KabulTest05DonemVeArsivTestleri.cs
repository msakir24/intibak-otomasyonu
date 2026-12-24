using System.Net;
using Intibak.Web.Domain;

namespace Intibak.Tests.Kabul;

/// <summary>
/// Yönerge Md. 33 kabul testi 5: "Panelde başvurular dönem seçilmeden listelenmez; arşiv dönemleri yalnızca görüntülenir."
/// SQL Server gerekmez (bellek verisi, gerçek giriş ve politikalar). Veriler sentetiktir; saat sabittir
/// (güncel dönem 2026–2027 Güz, arşiv 2025–2026 Bahar).
/// </summary>
public class KabulTest05DonemVeArsivTestleri(KabulUygulamasi uygulama) : IClassFixture<KabulUygulamasi>
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    private const int GuncelDonem = 1;
    private const int ArsivDonem = 2;

    private static async Task<string> MetinAsync(HttpResponseMessage yanit) =>
        WebUtility.HtmlDecode(await yanit.Content.ReadAsStringAsync(Iptal));

    /// <summary>Kabul 5, birinci yarı: dönem seçilmeden başvuru listesi (ve CSV) açılmaz; dönem sayfası başvuru listelemez.</summary>
    [Theory]
    [InlineData("/Bolum/Basvurular")]
    [InlineData("/Bolum/Basvurular?ara=Sentetik")]
    [InlineData("/Bolum/Basvurular/Csv")]
    [InlineData("/Bolum/Basvurular/Excel")]
    public async Task Kabul05_DonemSecilmedenBasvuruListesiAcilmaz(string adres)
    {
        using var istemci = await uygulama.OturumAcAsync("41001", Roller.KomisyonUyesi);

        using var yanit = await istemci.GetAsync(adres, Iptal);

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        var metin = await MetinAsync(yanit);
        Assert.DoesNotContain("M-2026-90001", metin);
        Assert.DoesNotContain("Sentetik Öğrenci", metin);
    }

    [Fact]
    public async Task Kabul05_DonemlerSayfasiBasvuruListelemezYalnizcaDonemleriGosterir()
    {
        using var istemci = await uygulama.OturumAcAsync("41002", Roller.KomisyonBaskani);

        using var yanit = await istemci.GetAsync("/Bolum", Iptal);

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var metin = await MetinAsync(yanit);
        Assert.Contains("/Bolum/Basvurular?donem=1", metin);
        Assert.Contains("/Bolum/Basvurular?donem=2", metin);
        // Tek tek başvuru, öğrenci adı veya başvuru numarası dönem seçilmeden görünmez.
        Assert.DoesNotContain("M-2026-90001", metin);
        Assert.DoesNotContain(KabulUygulamasi.ArsivBasvuruNo, metin);
        Assert.DoesNotContain("Sentetik Öğrenci", metin);
        Assert.DoesNotContain("Arşiv Öğrencisi", metin);
    }

    [Fact]
    public async Task Kabul05_OlmayanDonemBulunamaz()
    {
        using var istemci = await uygulama.OturumAcAsync("41003", Roller.BolumBaskani);

        using var yanit = await istemci.GetAsync("/Bolum/Basvurular?donem=99", Iptal);

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
    }

    /// <summary>Kabul 5, ikinci yarı: arşiv dönemi görüntülenir ama arşiv notu gösterilir; güncel dönemde not yoktur.</summary>
    [Fact]
    public async Task Kabul05_ArsivDonemiGoruntulenirAmaArsivNotuGosterilir()
    {
        using var istemci = await uygulama.OturumAcAsync("41004", Roller.KomisyonUyesi);

        var arsiv = await MetinAsync(await istemci.GetAsync($"/Bolum/Basvurular?donem={ArsivDonem}", Iptal));
        Assert.Contains(KabulUygulamasi.ArsivBasvuruNo, arsiv);
        Assert.Contains("Arşiv dönemi. Başvurular yalnızca görüntülenebilir.", arsiv);
        Assert.DoesNotContain("Öğrenci adına başvuru", arsiv);

        var guncel = await MetinAsync(await istemci.GetAsync($"/Bolum/Basvurular?donem={GuncelDonem}", Iptal));
        Assert.Contains("M-2026-90001", guncel);
        Assert.DoesNotContain("Arşiv dönemi.", guncel);
        Assert.Contains("Öğrenci adına başvuru", guncel);
    }

    [Fact]
    public async Task Kabul05_ArsivBasvurusununAyrintisiGoruntulenirAmaKomisyonFormuYoktur()
    {
        using var istemci = await uygulama.OturumAcAsync("41005", Roller.KomisyonBaskani);

        var arsiv = await MetinAsync(await istemci.GetAsync($"/Bolum/Basvurular/Ayrinti/{KabulUygulamasi.ArsivBasvuruId}", Iptal));
        Assert.Contains(KabulUygulamasi.ArsivBasvuruNo, arsiv);
        Assert.Contains("Arşiv dönemi. Başvuru yalnızca görüntülenebilir.", arsiv);
        Assert.DoesNotContain("KomisyonNotuKaydet", arsiv);
        Assert.DoesNotContain("KarariTamamla", arsiv);
        Assert.DoesNotContain("EslestirmeKaydet", arsiv);

        // Aynı rol, güncel dönemde değerlendirme formlarını görür (karşılaştırma: arşivde kapatılan şey gerçekten var).
        var guncel = await MetinAsync(await istemci.GetAsync("/Bolum/Basvurular/Ayrinti/1", Iptal));
        Assert.DoesNotContain("Arşiv dönemi.", guncel);
        Assert.Contains("KomisyonNotuKaydet", guncel);
    }

    /// <summary>
    /// Kabul 5: arşiv dönemindeki başvuruda yazma uçları kapalıdır (bulunamadı); güncel dönemdeki başvuruda aynı uçlar
    /// açıktır (burada geçersiz sürüm damgasıyla geri yönlendirilir, hiçbir şey kaydedilmez).
    /// </summary>
    [Theory]
    [InlineData("EslestirmeKaydet", "")]
    [InlineData("EslestirmeSil", "?eslestirmeId=1")]
    [InlineData("KararGir", "")]
    [InlineData("KomisyonNotuKaydet", "")]
    [InlineData("KarariTamamla", "")]
    [InlineData("KarariYenidenAc", "")]
    public async Task Kabul05_ArsivBasvurusundaYazmaUclariKapaliGuncelDonemdeAcik(string eylem, string sorgu)
    {
        using var istemci = await uygulama.OturumAcAsync("41006", Roller.KomisyonBaskani);
        var sayfa = await istemci.GetStringAsync("/Bolum/Basvurular/Ayrinti/1", Iptal);
        var belirtec = KabulUygulamasi.Belirtec(sayfa);
        Assert.NotEmpty(belirtec);

        async Task<HttpStatusCode> GonderAsync(int id)
        {
            using var icerik = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = belirtec,
                ["SurumDamgasi"] = "gecersiz",
            });
            using var yanit = await istemci.PostAsync($"/Bolum/Basvurular/{eylem}/{id}{sorgu}", icerik, Iptal);
            return yanit.StatusCode;
        }

        Assert.Equal(HttpStatusCode.NotFound, await GonderAsync(KabulUygulamasi.ArsivBasvuruId));
        Assert.Equal(HttpStatusCode.Redirect, await GonderAsync(1));
    }
}
