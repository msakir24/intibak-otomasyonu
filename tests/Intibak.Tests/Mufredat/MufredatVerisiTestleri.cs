using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;
using S = Intibak.Web.Services.MufredatAktarimi.MufredatSablonu;

namespace Intibak.Tests.Mufredat;

/// <summary>
/// Gerçek müfredat veri dosyaları (src/Intibak.Web/Data/Seed/Mufredat/BilgisayarMuhendisligi-NO-2026): PDF'ten aktarılan
/// verinin doğrulamadan hatasız geçtiği ve PDF'teki toplamlarla aynı olduğu. Veritabanı kullanılmaz.
/// Beklenen sayılar müfredat PDF'inden (Senato 24.07.2026, 2026-37) elle sayılmıştır.
/// </summary>
public class MufredatVerisiTestleri
{
    private static readonly string Klasor = Path.Combine(AppContext.BaseDirectory, "MufredatVerisi", "BilgisayarMuhendisligi-NO-2026");

    // Kimlikler veritabanındaki HasData kayıtlarıyla aynıdır (OgretimDilleri, HavuzTurleri).
    private static readonly MufredatReferanslari Referanslar = new(
        [new("Türkçe", 1), new("İngilizce", 2)],
        [new("Teknik", 1), new("Sosyal", 2)]);

    private static readonly Lazy<(AktarilacakMufredat? Sonuc, AktarimBildirimleri Bildirimler)> Gercek = new(() => Dogrula(Sayfalar()));

    private static List<AktarimSayfasi> Sayfalar() => CsvOkuyucu.KlasorOku(Klasor).Sayfalar.ToList();

    private static (AktarilacakMufredat? Sonuc, AktarimBildirimleri Bildirimler) Dogrula(IEnumerable<AktarimSayfasi> sayfalar)
    {
        var bildirimler = new AktarimBildirimleri();
        var yapi = YapiDogrulayici.Dogrula(new AktarimDosyasi(sayfalar.ToList()), bildirimler);
        return (yapi is null ? null : SatirDogrulayici.Dogrula(yapi, Referanslar, bildirimler), bildirimler);
    }

    private static AktarilacakMufredat Mufredat
    {
        get
        {
            var (sonuc, bildirimler) = Gercek.Value;
            Assert.Empty(bildirimler.Tumu);
            return Assert.IsType<AktarilacakMufredat>(sonuc);
        }
    }

    private static AktarilacakDers Ders(string kod) => Assert.Single(Mufredat.Dersler, d => d.Kod == kod);

    // ---- Doğrulama ----

    [Fact]
    public void VeriDosyalariHataVeUyariOlmadanDogrulanir()
    {
        var (sonuc, bildirimler) = Gercek.Value;
        Assert.Empty(bildirimler.Tumu);
        Assert.NotNull(sonuc);
        Assert.Equal("Bilgisayar Mühendisliği Lisans (Normal Öğretim) - Senato 24.07.2026, 2026-37", sonuc.Ad);
        Assert.Null(sonuc.YazOkuluYili); // yaz okulu durumu kaynaklarda yok
    }

    [Fact]
    public void DersSayilariVeTurleri()
    {
        Assert.Equal(118, Mufredat.Dersler.Count);
        Assert.Equal(39, Mufredat.Dersler.Count(d => d.Tur == DersTuru.Zorunlu));
        Assert.Equal(6, Mufredat.Dersler.Count(d => d.Tur == DersTuru.OrtakZorunlu));
        Assert.Equal(73, Mufredat.Dersler.Count(d => d.Tur == DersTuru.Secmeli));
        Assert.Equal(
            ["3301153", "3301154", "3301155", "3301253", "3301254", "3301255"],
            Mufredat.Dersler.Where(d => d.Tur == DersTuru.OrtakZorunlu).Select(d => d.Kod).Order());
    }

    [Fact]
    public void DersKodlariBenzersizVeHepsiYediHaneli_KodsuzKontenjanDersDegildir()
    {
        Assert.Equal(118, Mufredat.Dersler.Select(d => d.Kod).Distinct().Count());
        Assert.All(Mufredat.Dersler, d => Assert.Matches("^3301[0-9]{3}$", d.Kod));
        Assert.DoesNotContain(Mufredat.Dersler, d => d.Ad.Contains("SEÇMELİ DERS", StringComparison.Ordinal));
        Assert.DoesNotContain(Mufredat.Dersler, d => d.Ad.EndsWith('*'));
    }

    [Fact]
    public void YerelKrediVeAktsAyriTutulur()
    {
        Assert.Equal((3.5m, 6m), (Ders("3301152").Kredi, Ders("3301152").Akts));   // Fizik-1
        Assert.Equal((1m, 6m), (Ders("3301654").Kredi, Ders("3301654").Akts));     // Mühendislik Tasarımı
        Assert.Equal((12.5m, 20m), (Ders("3301851").Kredi, Ders("3301851").Akts)); // İşletmede Mesleki Eğitim
        Assert.Equal((3m, 7m), (Ders("3301451").Kredi, Ders("3301451").Akts));     // Mühendislik Matematiği
        Assert.Contains(Mufredat.Dersler, d => d.Kredi != d.Akts);
    }

    [Fact]
    public void TeorikVeUygulamaSaatleri()
    {
        Assert.All(Mufredat.Dersler, d => Assert.True(d.TeorikSaat is not null && d.UygulamaSaat is not null, d.Kod));
        Assert.Equal(((byte?)5, (byte?)15), (Ders("3301851").TeorikSaat, Ders("3301851").UygulamaSaat));
        Assert.Equal(((byte?)0, (byte?)2), (Ders("3301654").TeorikSaat, Ders("3301654").UygulamaSaat));
    }

    [Fact]
    public void YariyillarBirIleSekizArasindadir()
    {
        Assert.All(Mufredat.Dersler, d => Assert.InRange(d.Yariyil!.Value, (byte)1, (byte)8));
        Assert.Equal([8, 8, 7, 6, 4, 5, 4, 3],
            Enumerable.Range(1, 8).Select(y => Mufredat.Dersler.Count(d => d.Tur != DersTuru.Secmeli && d.Yariyil == y)));
    }

    [Fact]
    public void HerYariyil30AktsVePdfToplamlariylaAyni()
    {
        var toplamlar = MufredatOzeti.YariyilToplamlari(Mufredat);

        Assert.Equal(Enumerable.Range(1, 8).Select(y => (byte)y), toplamlar.Select(t => t.Yariyil));
        Assert.All(toplamlar, t => Assert.Equal(30m, t.Akts));
        Assert.Equal([21.5m, 22m, 23.5m, 22.5m, 22.5m, 20.5m, 21m, 14.5m], toplamlar.Select(t => t.Kredi));
        Assert.Equal([0, 0, 0, 1, 3, 2, 4, 0], toplamlar.Select(t => t.SecmeliYuvaSayisi));
        Assert.Equal(240m, toplamlar.Sum(t => t.Akts));
        Assert.Equal(168m, toplamlar.Sum(t => t.Kredi));
    }

    [Fact]
    public void OgretimDiliBolognadanYalnizcaYabanciDilIngilizce()
    {
        Assert.Equal(["3301155", "3301255"], Mufredat.Dersler.Where(d => d.OgretimDiliId == 2).Select(d => d.Kod).Order());
    }

    [Fact]
    public void IcerikBuAsamadaAktarilmaz()
    {
        Assert.All(Mufredat.Dersler, d => Assert.Null(d.Icerik));
        Assert.All(Mufredat.Dersler, d => Assert.Null(d.YazOkulu));
    }

    // ---- Seçmeli havuzlar ----

    [Fact]
    public void HavuzlarVeSecimKurallari()
    {
        Assert.Equal(["SOS-4", "TEK-5", "TEK-6", "TEK-7", "SOS-7"], Mufredat.Havuzlar.Select(h => h.Kod));
        Assert.Equal([2, 1, 1, 1, 2], Mufredat.Havuzlar.Select(h => h.HavuzTuruId)); // Sosyal=2, Teknik=1

        Assert.Equal(
            [("SOS-4", 4, 1, 2m, 2m), ("TEK-5", 5, 3, 3m, 4m), ("TEK-6", 6, 2, 3m, 4m), ("TEK-7", 7, 3, 3m, 4m), ("SOS-7", 7, 1, 2m, 2m)],
            Mufredat.SecimKurallari.Select(k => (k.HavuzKodu, (int)k.Yariyil, (int)k.SecimSayisi, k.YuvaKredisi!.Value, k.YuvaAkts!.Value)));
    }

    [Fact]
    public void HerSecmeliDersTamOlarakBirHavuzdaVeHavuzunYariyilinda()
    {
        var baglantilar = Mufredat.HavuzDersleri.ToLookup(b => b.DersKodu);
        var havuzYariyili = Mufredat.SecimKurallari.ToDictionary(k => k.HavuzKodu, k => k.Yariyil);

        Assert.Equal(73, Mufredat.HavuzDersleri.Count);
        Assert.All(Mufredat.Dersler.Where(d => d.Tur == DersTuru.Secmeli), d =>
        {
            var baglanti = Assert.Single(baglantilar[d.Kod]);
            Assert.Equal(havuzYariyili[baglanti.HavuzKodu], d.Yariyil);
        });
        Assert.DoesNotContain(Mufredat.HavuzDersleri, b => Ders(b.DersKodu).Tur != DersTuru.Secmeli);
        Assert.Equal([13, 18, 15, 19, 8],
            Mufredat.Havuzlar.Select(h => Mufredat.HavuzDersleri.Count(b => b.HavuzKodu == h.Kod)));
    }

    [Fact]
    public void MeslekiIngilizceAltinciYariyilHavuzundaDegilZorunludur()
    {
        Assert.Equal((DersTuru.Zorunlu, (byte?)6), (Ders("3301669").Tur, Ders("3301669").Yariyil));
        Assert.DoesNotContain(Mufredat.HavuzDersleri, b => b.DersKodu == "3301669");
    }

    // ---- Kaynak farkları ----

    [Fact]
    public void KaynakFarklariKayitAltinda_DerstePdfDegeriTutulur()
    {
        Assert.Equal(13, Mufredat.KaynakFarklari.Count);

        var akts = Assert.Single(Mufredat.KaynakFarklari, f => f.DersKodu == "3301776" && f.Alan == KaynakFarkiAlani.Akts);
        Assert.Equal(("4", "6"), (akts.EsasDeger, akts.KarsiDeger));
        Assert.Equal(4m, Ders("3301776").Akts);

        Assert.Equal(4m, Ders("3301754").Akts);
        Assert.Equal("GİRİŞİMCİLİK UYGULAMALARI", Ders("3301754").Ad);
        Assert.Equal(2, Mufredat.KaynakFarklari.Count(f => f.DersKodu == "3301754"));

        var tur = Assert.Single(Mufredat.KaynakFarklari, f => f.Alan == KaynakFarkiAlani.Tur);
        Assert.Equal(("3301669", "Zorunlu", "Seçmeli"), (tur.DersKodu, tur.EsasDeger, tur.KarsiDeger));
        Assert.All(Mufredat.KaynakFarklari, f => Assert.StartsWith("Bologna", f.KarsiKaynak));
    }

    // ---- Bütünlük: veri bozulursa doğrulama yakalar ----

    private static List<AktarimSayfasi> Degistir(string sayfaAdi, Func<AktarimSayfasi, AktarimSayfasi> degisim)
    {
        var sayfalar = Sayfalar();
        var i = sayfalar.FindIndex(s => s.Ad == sayfaAdi);
        sayfalar[i] = degisim(sayfalar[i]);
        return sayfalar;
    }

    private static AktarimSayfasi Satirlar(AktarimSayfasi s, IEnumerable<AktarimSatiri> satirlar) =>
        new(s.Ad, s.Basliklar, satirlar.ToList(), s.BaslikSatirNo);

    private static AktarimSatiri Yeni(AktarimSatiri satir, int no, int sutun, HucreDegeri deger) =>
        new(no, satir.Hucreler.Select((h, i) => i == sutun ? deger : h).ToList());

    [Fact]
    public void AyniDersIkiKezEklenemez()
    {
        var (sonuc, bildirimler) = Dogrula(Degistir(S.Dersler.Ad, s => Satirlar(s, [.. s.Satirlar, Yeni(s.Satirlar[0], 500, 0, s.Satirlar[0].Hucreler[0])])));

        Assert.Null(sonuc);
        Assert.Contains(bildirimler.Hatalar, h => h.Satir == 500 && h.Mesaj.Contains("birden fazla kez geçiyor"));
    }

    [Fact]
    public void EksikDersKoduRaporlanir()
    {
        var (sonuc, bildirimler) = Dogrula(Degistir(S.Dersler.Ad, s => Satirlar(s, s.Satirlar.Select((r, i) => i == 2 ? Yeni(r, r.ExcelSatirNo, 0, HucreDegeri.Bos) : r))));

        Assert.Null(sonuc);
        Assert.Contains(bildirimler.Hatalar, h => h.Satir == 4 && h.Sutun == S.DersKodu && h.Mesaj.Contains("boş bırakılamaz"));
    }

    [Fact]
    public void KrediVeAktsSutunlariAdlaOkunur_SiraDegisseDeKarismaz()
    {
        // Başlıkların sırası değişir (Kredi ile AKTS yer değiştirir); hücreler de aynı şekilde taşınır.
        var (sonuc, bildirimler) = Dogrula(Degistir(S.Dersler.Ad, s =>
        {
            int k = s.Basliklar.ToList().IndexOf(S.Kredi), a = s.Basliklar.ToList().IndexOf(S.Akts);
            string[] basliklar = [.. s.Basliklar];
            (basliklar[k], basliklar[a]) = (basliklar[a], basliklar[k]);
            return new AktarimSayfasi(s.Ad, basliklar, s.Satirlar.Select(r =>
            {
                HucreDegeri[] h = [.. r.Hucreler];
                (h[k], h[a]) = (h[a], h[k]);
                return new AktarimSatiri(r.ExcelSatirNo, h);
            }).ToList(), s.BaslikSatirNo);
        }));

        Assert.Empty(bildirimler.Hatalar);
        var fizik = Assert.Single(sonuc!.Dersler, d => d.Kod == "3301152");
        Assert.Equal((3.5m, 6m), (fizik.Kredi, fizik.Akts));
    }

    [Fact]
    public void YariyilDokuzReddedilir()
    {
        var (sonuc, bildirimler) = Dogrula(Degistir(S.Dersler.Ad, s => Satirlar(s, s.Satirlar.Select((r, i) =>
            i == 0 ? Yeni(r, r.ExcelSatirNo, s.Basliklar.ToList().IndexOf(S.Yariyil), HucreDegeri.MetinOlarak("9")) : r))));

        Assert.Null(sonuc);
        Assert.Contains(bildirimler.Hatalar, h => h.Satir == 2 && h.Sutun == S.Yariyil && h.Mesaj.Contains("En fazla 8"));
    }

    [Fact]
    public void FarkinEsasDegeriDerstekiDegerleUyusmazsaHatadir()
    {
        var (sonuc, bildirimler) = Dogrula(Degistir(S.KaynakFarklari.Ad, s => Satirlar(s, s.Satirlar.Select(r =>
            r.Hucreler[0].Metin == "3301776" ? Yeni(r, r.ExcelSatirNo, s.Basliklar.ToList().IndexOf(S.EsasDeger), HucreDegeri.MetinOlarak("5")) : r))));

        Assert.Null(sonuc);
        Assert.Contains(bildirimler.Hatalar, h => h.Sutun == S.EsasDeger && h.Mesaj.Contains("('4')"));
    }

    [Fact]
    public void AyniFarkIkiKezGirilemez_AyniDegerFarkDegildir()
    {
        var (_, tekrar) = Dogrula(Degistir(S.KaynakFarklari.Ad, s => Satirlar(s, [.. s.Satirlar, new AktarimSatiri(900, s.Satirlar[1].Hucreler)])));
        Assert.Contains(tekrar.Hatalar, h => h.Satir == 900 && h.Mesaj.Contains("zaten girilmiş"));

        var (_, ayni) = Dogrula(Degistir(S.KaynakFarklari.Ad, s => Satirlar(s, s.Satirlar.Select(r =>
            r.Hucreler[0].Metin == "3301776" ? Yeni(r, r.ExcelSatirNo, s.Basliklar.ToList().IndexOf(S.KarsiDeger), HucreDegeri.MetinOlarak("4")) : r))));
        Assert.Contains(ayni.Hatalar, h => h.Sutun == S.KarsiDeger && h.Mesaj.Contains("fark kaydı gerekmez"));
    }

    [Fact]
    public void KaynakFarklariSayfasiIstegeBaglidir()
    {
        var (sonuc, bildirimler) = Dogrula(Sayfalar().Where(s => s.Ad != S.KaynakFarklari.Ad));

        Assert.Empty(bildirimler.Tumu);
        Assert.Empty(sonuc!.KaynakFarklari);
    }
}
