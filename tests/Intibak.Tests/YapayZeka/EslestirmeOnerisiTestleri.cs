using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.YapayZeka;

namespace Intibak.Tests.YapayZeka;

// AŞ9.3: ad biçimi, sıralama ve önerinin kural kontrolleri. Gömücü sahtedir; SQL Server kullanılmaz, veriler sentetiktir.
public class EslestirmeOnerisiTestleri
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    // ---- Modele giden ad ----

    [Theory]
    [InlineData("İŞLETİM SİSTEMLERİ", false, "İşletim Sistemleri")]
    [InlineData("ATATÜRK İLK. ve İNKILAP TARİHİ-1", false, "Atatürk İlk. ve İnkılap Tarihi-1")]
    [InlineData("SES VE GÖRÜNTÜ", false, "Ses ve Görüntü")]
    [InlineData("FİZİK II", false, "Fizik II")]
    [InlineData("DISCRETE MATHEMATICS I", true, "Discrete Mathematics I")]
    [InlineData("TEKNİK İNGİLİZCE", true, "Teknik İngilizce")] // yabancı dilde alınmış ama adı Türkçe
    [InlineData("Web API Geliştirme", false, "Web API Geliştirme")]
    [InlineData("101", false, "101")]
    [InlineData("", false, "")]
    public void BuyukHarfliAdBasHarfiBuyukYazimaCevrilir(string ad, bool yabanciDil, string beklenen) =>
        Assert.Equal(beklenen, DersAdi.ModelMetni(ad, yabanciDil));

    // ---- Sıralama ----

    private static readonly IReadOnlyList<OneriDersi> Dersler =
    [
        new(1, "SENTETİK TARİH", "uygarlıklar, savaşlar"),
        new(2, "SENTETİK PROGRAMLAMA", "diziler, döngüler"),
        new(3, "GÖRSEL TASARIM", null),
        new(4, "OPTİK", "mercek, Programlama"),
    ];

    [Fact]
    public async Task IcerikYoksaAdVeBolumIcerigiBirlikteKullanilir()
    {
        var servis = new IcerikKarsilastirmaServisi(new SahteMetinGomucu());

        // Ad sırası 2'yi, içerik sırası yalnızca 4'ü yakın bulur; ikisi de öne çıkar.
        var sira = await servis.EnYakinlarAsync("Programlama", null, Dersler, Iptal);

        Assert.Equal(4, sira!.Count);
        Assert.Equal([2, 4], sira.Take(2).Order());
    }

    [Fact]
    public async Task IcerigiOlmayanDersAdlaBirinciOlabilir()
    {
        var servis = new IcerikKarsilastirmaServisi(new SahteMetinGomucu());

        Assert.Equal(3, (await servis.EnYakinlarAsync("Görsel Tasarım", null, Dersler, Iptal))![0]);
    }

    [Fact]
    public async Task IcerikVerilirseYalnizcaIcerigiOlanDerslerSiralanir_AdKullanilmaz()
    {
        var gomucu = new SahteMetinGomucu();
        var servis = new IcerikKarsilastirmaServisi(gomucu);

        var sira = await servis.EnYakinlarAsync("Görsel Tasarım", "1. hafta: döngüler\n2. hafta: diziler", Dersler, Iptal);

        Assert.Equal(2, sira![0]);
        Assert.DoesNotContain(3, sira);
        Assert.Equal(0, gomucu.Sayi("Görsel Tasarım"));
    }

    [Fact]
    public async Task MufredatGommeleriBellekteTutulur_KarsiDersinkiTutulmaz()
    {
        var gomucu = new SahteMetinGomucu();
        var servis = new IcerikKarsilastirmaServisi(gomucu);

        await servis.EnYakinlarAsync("Programlama", null, Dersler, Iptal);
        await servis.EnYakinlarAsync("Programlama", null, Dersler, Iptal);

        Assert.Equal(1, gomucu.Sayi("Sentetik Tarih"));
        Assert.Equal(1, gomucu.Sayi("uygarlıklar, savaşlar"));
        Assert.Equal(2, gomucu.Sayi("Programlama"));
    }

    [Fact]
    public async Task ModelYoksaNull_SiralanacakDersYoksaBosDoner()
    {
        var modelsiz = new IcerikKarsilastirmaServisi(new SahteMetinGomucu { Kullanilamaz = true });
        Assert.Null(await modelsiz.EnYakinlarAsync("Programlama", null, Dersler, Iptal));
        Assert.Null(await modelsiz.EnYakinlarAsync("Programlama", "diziler", Dersler, Iptal));

        var servis = new IcerikKarsilastirmaServisi(new SahteMetinGomucu());
        Assert.Empty((await servis.EnYakinlarAsync("Programlama", "diziler", [new(3, "GÖRSEL TASARIM", null)], Iptal))!);
        Assert.Empty((await servis.EnYakinlarAsync("Programlama", null, [], Iptal))!);
    }

    // ---- Kural kontrolleri ----

    private static TranskriptDersi Td(int id, HarfNotu not = HarfNotu.BB, decimal? akts = 5) =>
        new() { Id = id, Kod = $"K{id}", Ad = $"Ders {id}", HarfNotu = not, Akts = akts, Sira = id };

    private static Ders Bd(int id, decimal akts, DersTuru tur = DersTuru.Zorunlu) =>
        new() { Id = id, Kod = $"B{id}", Ad = $"Bölüm {id}", Akts = akts, Tur = tur };

    [Fact]
    public void KuralKontroluSirayiDegistirmez_UyariVeNotAyriVerilir()
    {
        // 5 AKTS: 7 AKTS'lik ders 2 eksik (uyarı), 6 AKTS'lik ders 1 eksik (izinli sınır).
        var oneri = EslestirmeOnerisi.Olustur([Td(1)], [Bd(1, 7), Bd(2, 6), Bd(3, 4)], 0, 120);

        Assert.Equal([1, 2, 3], oneri.Adaylar.Select(a => a.Ders.Id));
        Assert.Equal(["AKTS farkı 2"], oneri.Adaylar[0].Uyarilar);
        Assert.Null(oneri.Adaylar[0].NotOnerisi);
        Assert.Empty(oneri.Adaylar[1].Uyarilar);
        Assert.Equal(MuafiyetKarari.BB, oneri.Adaylar[1].NotOnerisi);
        Assert.Empty(oneri.Ciftler); // hiçbir ikili 5 AKTS'ye sığmaz
    }

    [Fact]
    public void CcAltiNotHerAdaydaUyaridir_NotVeCiftOnerilmez()
    {
        var oneri = EslestirmeOnerisi.Olustur([Td(1, HarfNotu.DC, 8)], [Bd(1, 4), Bd(2, 4)], 0, 120);

        Assert.All(oneri.Adaylar, a => Assert.Contains("K1: not DC, CC altında", a.Uyarilar));
        Assert.All(oneri.Adaylar, a => Assert.Null(a.NotOnerisi));
        Assert.Empty(oneri.Ciftler);
    }

    [Theory]
    [InlineData(116, false)] // 116 + 4 = 120: sınırda, aşılmaz
    [InlineData(117, true)]
    public void YuzdeElliSiniriAsilacaksaUyarilir(int muafAkts, bool uyari)
    {
        var aday = EslestirmeOnerisi.Olustur([Td(1)], [Bd(1, 4)], muafAkts, 120).Adaylar[0];

        Assert.Equal(uyari, aday.Uyarilar.Contains("Muaf sayılırsa %50 AKTS sınırı aşılır"));
        Assert.Empty(EslestirmeOnerisi.Olustur([Td(1)], [Bd(1, 4)], muafAkts, null).Adaylar[0].Uyarilar); // af: sınır yok
    }

    [Fact]
    public void BirIkiCiftleriAktsToplaminaGoreSecilir_OrtakZorunluIstisnasiCiftUretmez()
    {
        var oneri = EslestirmeOnerisi.Olustur([Td(1, akts: 8)],
            [Bd(1, 4), Bd(2, 6), Bd(3, 4), Bd(4, 2), Bd(5, 2), Bd(6, 5, DersTuru.OrtakZorunlu), Bd(7, 5, DersTuru.OrtakZorunlu)], 0, 120);

        Assert.Equal(EslestirmeOnerisi.EnFazlaCift, oneri.Ciftler.Count);
        Assert.Equal([(1, 3), (1, 4), (1, 5)], oneri.Ciftler.Select(c => (c.Birinci.Id, c.Ikinci.Id)));

        // 5 + 5 > 8: AKTS aranmayan iki ortak zorunlu ders de çift olarak önerilmez.
        Assert.Empty(EslestirmeOnerisi.Olustur([Td(1, akts: 8)],
            [Bd(6, 5, DersTuru.OrtakZorunlu), Bd(7, 5, DersTuru.OrtakZorunlu)], 0, 120).Ciftler);
    }

    [Fact]
    public void CokBirdeAktsToplamiToleranssizKarsilastirilir_CiftOnerilmez()
    {
        var oneri = EslestirmeOnerisi.Olustur([Td(1, akts: 2), Td(2, HarfNotu.AA, 3)], [Bd(1, 6), Bd(2, 5), Bd(3, 2)], 0, 120);

        Assert.Equal(["AKTS toplamı 5, hedef 6"], oneri.Adaylar[0].Uyarilar);
        Assert.Equal(MuafiyetKarari.AA, oneri.Adaylar[1].NotOnerisi);
        Assert.Empty(oneri.Ciftler);
    }
}
