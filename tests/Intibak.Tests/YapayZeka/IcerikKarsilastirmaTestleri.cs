using Intibak.Web.Services.YapayZeka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Intibak.Tests.YapayZeka;

// Konu ayırma, sıralama ve eşleştirme; gerçek model ve SQL Server kullanılmaz.
public class IcerikKarsilastirmaTestleri
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;

    // ---- Konu ayırma ----

    [Fact]
    public void HaftalikBaslikVarsaYalnizcaOBolumOkunur_HaftaEtiketiVeSinavSatiriAtilir()
    {
        const string metin = "Dersin amacı\nTemel kavramları öğretmek, uygulatmak.\n\nHaftalık içerik\r\n"
            + "1. hafta: Kümeler, Fonksiyonlar\n2. Hafta - Limit; Süreklilik\nHafta 3: Türev\n8. hafta: Ara sınav\n"
            + "9. hafta: kümeler\n\nDers öğrenim çıktıları\n1. Problem çözer.";

        Assert.Equal(["Kümeler", "Fonksiyonlar", "Limit", "Süreklilik", "Türev"], KonuAyirici.Ayir(metin));
    }

    [Fact]
    public void BaslikYoksaTumMetinBolunur_ParantezOndalikVeKisaltmaBolunmez()
    {
        const string metin = "- Merkezi ölçüler (ortalama, mod, ortanca), 2. derece denklemler. Python 3.12 ile ASP.NET\n"
            + "• Yığın, kuyruk vb. yapılar\n3) Ağ: Lab: 1,5 saat";

        Assert.Equal(
            ["Merkezi ölçüler (ortalama, mod, ortanca)", "2. derece denklemler", "Python 3.12 ile ASP.NET",
                "Yığın", "kuyruk vb. yapılar", "Ağ", "1,5 saat"],
            KonuAyirici.Ayir(metin));
    }

    [Theory]
    [InlineData("FINAL")]
    [InlineData("MIDTERM")]
    [InlineData("VIZE")]
    [InlineData("VİZE")]
    [InlineData("Vize")]
    [InlineData("FINAL EXAM")]
    [InlineData("MIDTERM EXAM")]
    [InlineData("LAB")]
    public void SinavVeEtiketSozcukleriHerYazimdaElenir(string sozcuk) =>
        Assert.Equal(["Yığın"], KonuAyirici.Ayir($"Yığın, {sozcuk}"));

    [Fact]
    public void HarfTasimayanMetindenKonuCikmaz() => Assert.Empty(KonuAyirici.Ayir("1. hafta: -\n\n12, 34; 56."));

    // ---- Sıralama ve konu eşleştirme ----

    private static KarsilastirmaDersi Ders(int id, string icerik) => new(id, $"SNT{id}", $"Sentetik Ders {id}", icerik);

    private static readonly IReadOnlyList<KarsilastirmaDersi> Dersler =
    [
        Der(1, "tarih, coğrafya"),
        Der(2, "diziler, döngüler, fonksiyonlar"),
        Der(3, "diziler, matris"),
        Der(4, "optik"),
        Der(5, "akustik"),
        Der(6, "seramik"),
        Der(7, "heykel"),
    ];

    private static KarsilastirmaDersi Der(int id, string icerik) => Ders(id, icerik);

    [Fact]
    public async Task EnYakinBesDersSiralanir_IlkSiradakiSecilir_HerBolumKonusununYaninaEnYakinKonuYazilir()
    {
        var servis = new IcerikKarsilastirmaServisi(new SahteMetinGomucu());

        var sonuc = await servis.KarsilastirAsync("döngüler, diziler, iç içe döngüler, fonksiyonlar", Dersler, null, Iptal);

        Assert.NotNull(sonuc);
        Assert.Equal(IcerikKarsilastirmaServisi.SiralamaSayisi, sonuc.EnYakinlar.Count);
        Assert.Equal([2, 3], sonuc.EnYakinlar.Take(2).Select(d => d.Id));
        Assert.Equal(2, sonuc.Secilen.Id);
        Assert.Equal(
            [new("diziler", "diziler"), new("döngüler", "döngüler"), new("fonksiyonlar", "fonksiyonlar")],
            sonuc.Konular);
        Assert.False(sonuc.KonularKisaltildi);
    }

    [Theory]
    [InlineData(4, 4)]   // sıralamanın dışındaki ders de seçilebilir
    [InlineData(999, 2)] // bu müfredatta olmayan kimlik yok sayılır
    public async Task SecilenDersinKonulariGosterilir(int secilen, int beklenen)
    {
        var servis = new IcerikKarsilastirmaServisi(new SahteMetinGomucu());

        var sonuc = await servis.KarsilastirAsync("diziler, döngüler, fonksiyonlar", Dersler, secilen, Iptal);

        Assert.Equal(beklenen, sonuc!.Secilen.Id);
    }

    [Fact]
    public async Task BolumGommeleriOnbellektenGelir_KonuGommesiYalnizcaSecilenDersIcinHesaplanir_YapistirilanSaklanmaz()
    {
        var gomucu = new SahteMetinGomucu();
        var servis = new IcerikKarsilastirmaServisi(gomucu);
        const string karsi = "diziler, döngüler";

        await servis.KarsilastirAsync(karsi, Dersler, null, Iptal);
        await servis.KarsilastirAsync(karsi, Dersler, null, Iptal);

        foreach (var ders in Dersler) Assert.Equal(1, gomucu.Sayi(ders.Icerik));
        Assert.Equal(1, gomucu.Sayi("fonksiyonlar")); // seçilen dersin konusu
        Assert.Equal(0, gomucu.Sayi("coğrafya"));     // seçilmeyen dersin konusu hesaplanmaz
        Assert.Equal(2, gomucu.Sayi(karsi));          // yapıştırılan metin her seferinde yeniden

        // İçerik değişirse özet değişir; eski gömme kullanılmaz.
        await servis.KarsilastirAsync(karsi, [Ders(1, "tarih, arkeoloji")], null, Iptal);
        Assert.Equal(1, gomucu.Sayi("tarih, arkeoloji"));
    }

    [Fact]
    public async Task SiralamaKonuListesindenYapilir_AmacVeCiktiParagraflariKarismaz()
    {
        var gomucu = new SahteMetinGomucu();
        const string icerik = "Dersin amacı\nGenel amaç paragrafı.\n\nHaftalık içerik\n1. hafta: Kümeler\n2. hafta: Limit\n\n"
            + "Ders öğrenim çıktıları\n1. Çıktı paragrafı.";

        await new IcerikKarsilastirmaServisi(gomucu).KarsilastirAsync("1. Limit\n2. Türev", [Ders(1, icerik)], null, Iptal);

        Assert.Equal(1, gomucu.Sayi("Kümeler, Limit"));
        Assert.Equal(1, gomucu.Sayi("Limit, Türev"));
        Assert.Equal(0, gomucu.Sayi(icerik));
    }

    [Fact]
    public async Task KonuSayisiSinirlanirVeBildirilir()
    {
        var uzun = string.Join(", ", Enumerable.Range(1, IcerikKarsilastirmaServisi.EnFazlaKonu + 5).Select(i => $"konu{i}"));
        var servis = new IcerikKarsilastirmaServisi(new SahteMetinGomucu());

        var sonuc = await servis.KarsilastirAsync("konu1", [Ders(1, uzun)], null, Iptal);

        Assert.Equal(IcerikKarsilastirmaServisi.EnFazlaKonu, sonuc!.Konular.Count);
        Assert.True(sonuc.KonularKisaltildi);
    }

    [Fact]
    public async Task ModelYoksaSonucUretilmez() =>
        Assert.Null(await new IcerikKarsilastirmaServisi(new SahteMetinGomucu { Kullanilamaz = true })
            .KarsilastirAsync("diziler", Dersler, null, Iptal));

    [Fact]
    public async Task EszamanliKarsilastirmalarSirayaAlinir()
    {
        var gomucu = new SahteMetinGomucu { Gecikme = TimeSpan.FromMilliseconds(5) };
        var servis = new IcerikKarsilastirmaServisi(gomucu);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            Task.Run(() => servis.KarsilastirAsync($"diziler, konu{i}", Dersler, null, Iptal), Iptal)));

        Assert.Equal(1, gomucu.EnFazlaEszamanli);
    }

    // ---- Gerçek gömücü: model yokken uygulama akışı bozulmaz ----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Z:\\olmayan-model-klasoru")]
    public void ModelKlasoruYoksaGommeYapilmaz(string? klasor)
    {
        var ayar = new ConfigurationBuilder()
            .AddInMemoryCollection([new(OnnxMetinGomucu.KlasorAnahtari, klasor)]).Build();
        using var gomucu = new OnnxMetinGomucu(ayar, NullLogger<OnnxMetinGomucu>.Instance);

        Assert.Null(gomucu.Gom("sentetik metin"));
    }

    [Fact]
    public void BozukModelDosyasiHataFirlatmaz()
    {
        var klasor = Directory.CreateTempSubdirectory("intibak-bozuk-model-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(klasor, "sentencepiece.bpe.model"), "bozuk");
            File.WriteAllText(Path.Combine(klasor, "model.onnx"), "bozuk");
            var ayar = new ConfigurationBuilder()
                .AddInMemoryCollection([new(OnnxMetinGomucu.KlasorAnahtari, klasor)]).Build();
            using var gomucu = new OnnxMetinGomucu(ayar, NullLogger<OnnxMetinGomucu>.Instance);

            Assert.Null(gomucu.Gom("sentetik metin"));
        }
        finally
        {
            Directory.Delete(klasor, recursive: true);
        }
    }
}
