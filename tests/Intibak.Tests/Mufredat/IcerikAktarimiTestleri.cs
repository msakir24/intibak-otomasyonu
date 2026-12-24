using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;
using static Intibak.Tests.MufredatAktarimi.SentetikTablo;

namespace Intibak.Tests.Mufredat;

/// <summary>
/// Bologna içerik anlık görüntüsünün (Icerik/Bologna İçerikleri.csv) okunması ve aktarım planı (B5.2). Veritabanı
/// kullanılmaz: müfredattaki dersler, gerçek müfredat dosyalarından aktarımdaki gibi kurulur. Planın veritabanına
/// uygulanması (tek transaction, yalnızca içerik alanları) IcerikKaydedici'dedir ve gerçek veritabanında
/// "--geri-alma-denemesi" ile doğrulanır.
/// </summary>
public class IcerikAktarimiTestleri
{
    private static readonly string Klasor = Path.Combine(AppContext.BaseDirectory, "MufredatVerisi", "BilgisayarMuhendisligi-NO-2026");
    private static readonly DateTime Erisim = new(2026, 10, 30, 17, 11, 54, DateTimeKind.Utc);

    private static AktarimSayfasi Dosya() => CsvOkuyucu.KlasorOku(Path.Combine(Klasor, "Icerik")).Sayfalar.Single();

    private static readonly Lazy<IReadOnlyList<IcerikKaydi>> Kayitlar = new(() =>
    {
        var b = new AktarimBildirimleri();
        var kayitlar = IcerikAktarimi.Oku(Dosya(), b);
        Assert.Empty(b.Tumu);
        return kayitlar!;
    });

    // Müfredattaki 118 ders, veritabanındaki gibi kimlikleriyle ve içerikleri henüz alınmamış hâlde.
    private static List<MevcutDersIcerigi> AlinmamisDersler()
    {
        var b = new AktarimBildirimleri();
        var m = SatirDogrulayici.Dogrula(YapiDogrulayici.Dogrula(CsvOkuyucu.KlasorOku(Klasor), b)!,
            new MufredatReferanslari([new("Türkçe", 1), new("İngilizce", 2)], [new("Teknik", 1), new("Sosyal", 2)]), b)!;
        return m.Dersler.Select((d, i) => new MevcutDersIcerigi(1000 + i, d.Kod, IcerikDurumu.Alinmadi, null, null, null, null)).ToList();
    }

    private static (IcerikAktarimPlani? Plan, AktarimBildirimleri B) Planla(IReadOnlyList<MevcutDersIcerigi> dersler, IReadOnlyList<IcerikKaydi>? kayitlar = null)
    {
        var b = new AktarimBildirimleri();
        return (IcerikAktarimi.PlanHazirla(dersler, kayitlar ?? Kayitlar.Value, "Bologna İçerikleri", b), b);
    }

    // ---- Anlık görüntü dosyası ----

    [Fact]
    public void DosyaHatasizOkunur_118DersTamOlarakBirKez()
    {
        Assert.Equal(118, Kayitlar.Value.Count);
        Assert.Equal(118, Kayitlar.Value.Select(k => k.Kod).Distinct().Count());
    }

    [Fact]
    public void Tam112_Eksik3_Bulunamayan3()
    {
        var k = Kayitlar.Value;
        Assert.Equal(112, k.Count(x => x.Durum == IcerikDurumu.Mevcut));
        Assert.Equal(["3301156", "3301257", "3301772"], k.Where(x => x.Durum == IcerikDurumu.Eksik).Select(x => x.Kod).Order());
        Assert.Equal(["3301669", "3301775", "3301776"], k.Where(x => x.Durum == IcerikDurumu.Yok).Select(x => x.Kod).Order());
    }

    [Fact]
    public void BulunamayanIcerikBos_DigerleriDolu()
    {
        Assert.All(Kayitlar.Value.Where(x => x.Durum == IcerikDurumu.Yok), x => Assert.Null(x.Icerik));
        Assert.All(Kayitlar.Value.Where(x => x.Durum != IcerikDurumu.Yok), x => Assert.False(string.IsNullOrWhiteSpace(x.Icerik)));
        Assert.All(Kayitlar.Value.Where(x => x.Durum == IcerikDurumu.Mevcut), x =>
        {
            Assert.Contains("Haftalık içerik", x.Icerik);
            Assert.Contains("15. hafta:", x.Icerik);
        });
    }

    [Fact]
    public void EksikIcerikTamamlanmaz_KaynaktaYazdigiGibiDurur()
    {
        var giris = Assert.Single(Kayitlar.Value, x => x.Kod == "3301156");
        Assert.Contains("14. hafta:", giris.Icerik);
        Assert.DoesNotContain("15. hafta:", giris.Icerik);

        var isg = Assert.Single(Kayitlar.Value, x => x.Kod == "3301257");
        Assert.Contains("10. hafta: Ara sınav", isg.Icerik);
        Assert.Contains("1. hafta: -", isg.Icerik);
    }

    [Fact]
    public void KaynakAdiAdresiVeErisimZamaniHerKayittaVar()
    {
        Assert.All(Kayitlar.Value, x =>
        {
            Assert.Equal("Selçuk Üniversitesi Bologna Bilgi Paketi", x.KaynakAdi);
            Assert.StartsWith("https://bologna.selcuk.edu.tr/tr/DersDetay/teknoloji-bilgisayar_muhendisligi-bilgisayar_muhendisligi-lisans?key=", x.KaynakAdresi);
            Assert.Equal(Erisim, x.ErisimZamani);
            Assert.Equal(DateTimeKind.Utc, x.ErisimZamani.Kind);
        });
        Assert.Equal(118, Kayitlar.Value.Select(x => x.KaynakAdresi).Distinct().Count());
    }

    // ---- Plan ----

    [Fact]
    public void IlkAktarim_118DersKodlaEslesirVeYazilir()
    {
        var dersler = AlinmamisDersler();
        var (plan, b) = Planla(dersler);

        Assert.Empty(b.Tumu);
        Assert.Equal(118, plan!.Yazilacak.Count);
        Assert.Empty(plan.Ayni);
        var kimlik = dersler.ToDictionary(d => d.Id, d => d.Kod);
        Assert.All(plan.Yazilacak, y => Assert.Equal(kimlik[y.DersId], y.Kayit.Kod));
        Assert.Equal(118, plan.Yazilacak.Select(y => y.DersId).Distinct().Count());
    }

    [Fact]
    public void TekrarAktarimdaHicbirSeyYazilmaz()
    {
        var kayit = Kayitlar.Value.ToDictionary(k => k.Kod);
        var aktarilmis = AlinmamisDersler().Select(d =>
        {
            var k = kayit[d.Kod];
            return d with { Durum = k.Durum, Icerik = k.Icerik, Kaynak = k.KaynakAdresi, KaynakAdi = k.KaynakAdi, AlinmaZamani = k.ErisimZamani };
        }).ToList();

        var (plan, b) = Planla(aktarilmis);

        Assert.Empty(b.Tumu);
        Assert.Empty(plan!.Yazilacak);
        Assert.Equal(118, plan.Ayni.Count);
    }

    [Fact]
    public void BaskaDegerleGirilmisIcerikUzerineYazilmaz_PlanTumuyleReddedilir()
    {
        var dersler = AlinmamisDersler();
        var i = dersler.FindIndex(d => d.Kod == "3301151");
        dersler[i] = dersler[i] with
        {
            Durum = IcerikDurumu.Mevcut, Icerik = "Bölümün girdiği içerik (sentetik)", Kaynak = "https://ornek.invalid/x",
            KaynakAdi = "Bölüm", AlinmaZamani = Erisim,
        };

        var (plan, b) = Planla(dersler);

        Assert.Null(plan); // kısmi plan yok: diğer 117 ders de yazılmaz
        Assert.Contains(b.Hatalar, h => h.Mesaj.Contains("'3301151'") && h.Mesaj.Contains("üzerine yazılmaz"));
    }

    [Fact]
    public void MufredattaOlmayanKodVeDosyadaOlmayanDersHatadir()
    {
        var dersler = AlinmamisDersler();
        dersler.Add(new MevcutDersIcerigi(9999, "3309999", IcerikDurumu.Alinmadi, null, null, null, null));
        var kayitlar = Kayitlar.Value.Select(k => k.Kod == "3301151" ? k with { Kod = "3308888" } : k).ToList();

        var (plan, b) = Planla(dersler, kayitlar);

        Assert.Null(plan);
        Assert.Contains(b.Hatalar, h => h.Mesaj.Contains("'3308888' müfredatta yok"));
        Assert.Contains(b.Hatalar, h => h.Mesaj.Contains("'3309999' dersi dosyada yok"));
        Assert.Contains(b.Hatalar, h => h.Mesaj.Contains("'3301151' dersi dosyada yok"));
    }

    [Fact]
    public void BosDosyaMufredatiKapsamaz_HicbirSeyYazilmaz()
    {
        var (plan, b) = Planla(AlinmamisDersler(), []);

        Assert.Null(plan);
        Assert.Equal(118, b.Hatalar.Count(h => h.Mesaj.Contains("dosyada yok")));
    }

    // ---- Dosya kuralları ----

    private static readonly string[] Basliklar =
        [IcerikAktarimi.DersKodu, IcerikAktarimi.Durum, IcerikAktarimi.KaynakAdi, IcerikAktarimi.KaynakAdresi, IcerikAktarimi.ErisimZamani, IcerikAktarimi.IcerikSutunu];

    private static (IReadOnlyList<IcerikKaydi>? Kayitlar, AktarimBildirimleri B) Oku(params object?[]?[] satirlar)
    {
        var b = new AktarimBildirimleri();
        return (IcerikAktarimi.Oku(Sayfa("Bologna İçerikleri", Basliklar, satirlar), b), b);
    }

    private const string Adres = "https://bologna.selcuk.edu.tr/tr/DersDetay/ornek?key=sentetik";

    [Theory]
    [InlineData("Bulunamadı", "uydurma içerik", "boş olmalıdır")]
    [InlineData("Mevcut", null, "boş olamaz")]
    [InlineData("Eksik", null, "boş olamaz")]
    [InlineData("Tam", "metin", "geçerli bir değer değil")]
    public void DurumVeIcerikTutarliOlmali(string durum, string? icerik, string beklenen)
    {
        var (kayitlar, b) = Oku(["TST101", durum, "Bologna", Adres, "2026-10-30T17:11:54Z", icerik]);
        Assert.Null(kayitlar);
        Assert.Contains(b.Hatalar, h => h.Mesaj.Contains(beklenen));
    }

    [Theory]
    [InlineData("http://bologna.selcuk.edu.tr/x", "2026-10-30T17:11:54Z", "https")]
    [InlineData("bologna.selcuk.edu.tr/x", "2026-10-30T17:11:54Z", "https")]
    [InlineData(Adres, "30.10.2026 20:11", "UTC")]
    [InlineData(Adres, "2026-10-30T20:11:54+03:00", "UTC")]
    public void KaynakAdresiHttpsVeErisimZamaniUtcOlmali(string adres, string zaman, string beklenen)
    {
        var (kayitlar, b) = Oku(["TST101", "Mevcut", "Bologna", adres, zaman, "metin"]);
        Assert.Null(kayitlar);
        Assert.Contains(b.Hatalar, h => h.Mesaj.Contains(beklenen));
    }

    [Fact]
    public void AyniKodIkiKezGecemez()
    {
        var (kayitlar, b) = Oku(
            ["TST101", "Mevcut", "Bologna", Adres, "2026-10-30T17:11:54Z", "metin"],
            ["tst101", "Bulunamadı", "Bologna", Adres, "2026-10-30T17:11:54Z", null]);
        Assert.Null(kayitlar);
        Assert.Contains(b.Hatalar, h => h.Mesaj.Contains("birden fazla kez"));
    }

    [Fact]
    public void ZorunluSutunEksikseDosyaReddedilir()
    {
        var b = new AktarimBildirimleri();
        var kayitlar = IcerikAktarimi.Oku(Sayfa("Bologna İçerikleri", Basliklar[..5], ["TST101", "Mevcut", "Bologna", Adres, "2026-10-30T17:11:54Z"]), b);
        Assert.Null(kayitlar);
        Assert.Contains(b.Hatalar, h => h.Sutun == IcerikAktarimi.IcerikSutunu);
    }
}
