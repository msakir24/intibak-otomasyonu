using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;
using static Intibak.Tests.MufredatAktarimi.SentetikTablo;
using S = Intibak.Web.Services.MufredatAktarimi.MufredatSablonu;

namespace Intibak.Tests.MufredatAktarimi;

// Sentetik veri; gerçek müfredat değildir. Referans kimlikleri de testte uydurulmuştur.
public class SatirDogrulayiciTestleri
{
    private static readonly MufredatReferanslari Referanslar = new(
        [new("Türkçe", 1), new("İngilizce", 2)],
        [new("Teknik", 1), new("Sosyal", 2)]);

    private static (AktarilacakMufredat? Sonuc, AktarimBildirimleri Bildirimler) Dogrula(IEnumerable<AktarimSayfasi> sayfalar)
    {
        var bildirimler = new AktarimBildirimleri();
        var yapi = YapiDogrulayici.Dogrula(Dosya(sayfalar), bildirimler);
        Assert.NotNull(yapi); // bu testler yalnızca satır doğrulamasını sınar
        return (SatirDogrulayici.Dogrula(yapi, Referanslar, bildirimler), bildirimler);
    }

    private static List<AktarimSayfasi> Ile(params AktarimSayfasi[] degisenler)
    {
        var sayfalar = GecerliSayfalar();
        foreach (var yeni in degisenler)
        {
            sayfalar[sayfalar.FindIndex(s => s.Ad == yeni.Ad)] = yeni;
        }
        return sayfalar;
    }

    // Sütun sırası: Ders kodu, Ders adı, Yarıyıl, Kredi, AKTS, Öğretim dili, Ders türü, Yaz okulu, Sıra, Ders içeriği
    private static AktarimSayfasi Dersler(params object?[]?[] satirlar) => Sayfa(S.Dersler.Ad, Basliklar(S.Dersler), satirlar);
    private static AktarimSayfasi Havuzlar(params object?[]?[] satirlar) => Sayfa(S.SecmeliHavuzlar.Ad, Basliklar(S.SecmeliHavuzlar), satirlar);
    // Sütun sırası: Havuz kodu, Yarıyıl, Seçim sayısı, Yuva kredisi, Yuva AKTS, Sıra
    private static AktarimSayfasi Kurallar(params object?[]?[] satirlar) => Sayfa(S.SecimKurallari.Ad, Basliklar(S.SecimKurallari), satirlar);
    private static AktarimSayfasi Baglantilar(params object?[]?[] satirlar) => Sayfa(S.HavuzDersleri.Ad, Basliklar(S.HavuzDersleri), satirlar);

    private static void HataVar(AktarimBildirimleri b, string sayfa, int? satir, string sutun, string mesajParcasi) =>
        Assert.Contains(b.Hatalar, h => h.Sayfa == sayfa && h.Satir == satir && h.Sutun == sutun && h.Mesaj.Contains(mesajParcasi));

    // ---- Geçerli dosya ----

    [Fact]
    public void GecerliDosya_BildirimsizMufredatUretir()
    {
        var (sonuc, bildirimler) = Dogrula(GecerliSayfalar());

        Assert.Empty(bildirimler.Tumu);
        Assert.NotNull(sonuc);
        Assert.Equal("TEST MÜFREDATI (sentetik)", sonuc.Ad);
        Assert.Equal((short)2026, sonuc.YazOkuluYili);

        Assert.Equal(
            [
                new AktarilacakDers("TST101", "Sentetik Ders", 1, 3m, 5m, 1, DersTuru.Zorunlu, YazOkuluDurumu.Aciliyor, null, null),
                new AktarilacakDers("TST301", "Sentetik Seçmeli", null, 2m, 4m, 2, DersTuru.Secmeli, null, null, null),
            ],
            sonuc.Dersler);
        Assert.Equal([new AktarilacakHavuz("HVZ-T", "Sentetik Havuz", 1)], sonuc.Havuzlar);
        Assert.Equal([new AktarilacakSecimKurali("HVZ-T", 5, 1, null, null, 1)], sonuc.SecimKurallari);
        Assert.Equal([new AktarilacakHavuzDersi("HVZ-T", "TST301")], sonuc.HavuzDersleri);
    }

    [Fact]
    public void MetinVeOndalikDegerler_KirpilirVeVirgulleOkunur()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            ["  TST101 ", " Sentetik  Ders ", 1, "3,5", "4.25", " türkçe ", "ZORUNLU", null, null, "  satır 1\nsatır 2  "],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.Empty(bildirimler.Hatalar);
        var ders = sonuc!.Dersler[0];
        Assert.Equal("TST101", ders.Kod);
        Assert.Equal("Sentetik  Ders", ders.Ad); // aradaki boşluklar korunur
        Assert.Equal(3.5m, ders.Kredi);
        Assert.Equal(4.25m, ders.Akts);
        Assert.Equal(1, ders.OgretimDiliId);
        Assert.Equal("satır 1\nsatır 2", ders.Icerik);
    }

    // ---- Hücre hataları ----

    [Fact]
    public void HatalarinHepsiBirlikteRaporlanirVeSonucOlusmaz()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            [null, "Sentetik Ders", 1, -1, "5,123", "Almanca", "Seçmeli havuz", "Belki", null, null],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.Dersler.Ad, 2, S.DersKodu, "boş bırakılamaz");
        HataVar(bildirimler, S.Dersler.Ad, 2, S.Kredi, "Sıfırdan küçük olamaz");
        HataVar(bildirimler, S.Dersler.Ad, 2, S.Akts, "ondalık basamak");
        HataVar(bildirimler, S.Dersler.Ad, 2, S.OgretimDili, "'Almanca' geçerli bir değer değil");
        HataVar(bildirimler, S.Dersler.Ad, 2, S.DersTuru, "'Seçmeli havuz' geçerli bir değer değil");
        HataVar(bildirimler, S.Dersler.Ad, 2, S.YazOkulu, "'Belki' geçerli bir değer değil");
    }

    [Fact]
    public void UzunlukSinirlari_VeritabaniSutunlariylaAynidir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(
            Dersler(
                [new string('K', 17), new string('A', 201), 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
                ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null]),
            Havuzlar(["HVZ-T", new string('A', 151), "Teknik"]),
            MufredatSayfasi((S.MufredatAdiAlani, new string('M', 201)), (S.YazOkuluYiliAlani, 2026))));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.Dersler.Ad, 2, S.DersKodu, "En fazla 16 karakter");
        HataVar(bildirimler, S.Dersler.Ad, 2, S.DersAdi, "En fazla 200 karakter");
        HataVar(bildirimler, S.SecmeliHavuzlar.Ad, 2, S.HavuzAdi, "En fazla 150 karakter");
        HataVar(bildirimler, S.MufredatSayfasi, 2, S.MufredatAdiAlani, "En fazla 200 karakter");
    }

    [Fact]
    public void MufredatAdiBosHatadir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(MufredatSayfasi((S.MufredatAdiAlani, "   "), (S.YazOkuluYiliAlani, 2026))));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.MufredatSayfasi, 2, S.MufredatAdiAlani, "boş bırakılamaz");
    }

    // ---- Yarıyıl ----

    [Theory]
    [InlineData("Zorunlu")]
    [InlineData("Ortak zorunlu")]
    public void ZorunluDersteYariyilBosHatadir(string tur)
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", null, 3, 5, "Türkçe", tur, "Açılıyor", null, null],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.Dersler.Ad, 2, S.Yariyil, "yarıyıl boş bırakılamaz");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]   // lisans programı 8 yarıyıl
    [InlineData(256)] // tinyint
    public void YariyilAraligiDisindaHatadir(int yariyil)
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", yariyil, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
            ["TST301", "Sentetik Seçmeli", yariyil, 2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.Null(sonuc);
        Assert.Equal(2, bildirimler.Hatalar.Count(h => h.Sutun == S.Yariyil));
    }

    [Fact]
    public void SecmeliDersteYariyilDoluysaSaklanir()
    {
        var (sonuc, _) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
            ["TST301", "Sentetik Seçmeli", 6, 2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.Equal((byte)6, sonuc!.Dersler[1].Yariyil);
    }

    // ---- Kodlar ve bağlantılar ----

    [Fact]
    public void KodBaglantilari_TurkceKurallarlaBuyukKucukHarfeDuyarsiz()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(
            Dersler(
                ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
                ["SEÇİM301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null]),
            Kurallar(["hvz-t", 5, 1, null, null, null]),
            Baglantilar(["Hvz-T", "seçim301"])));

        Assert.Empty(bildirimler.Tumu);
        Assert.Equal("seçim301", sonuc!.HavuzDersleri[0].DersKodu); // dosyada yazıldığı gibi
    }

    [Fact]
    public void NoktasizIIleYazilanKodEslesmez()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(
            Dersler(
                ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
                ["SEÇİM301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null]),
            Baglantilar(["HVZ-T", "SECIM301"])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.HavuzDersleri.Ad, 2, S.DersKodu, "'SECIM301' ders kodu 'Dersler' sayfasında bulunamadı");
    }

    [Fact]
    public void TekrarlananDersKodu_HataVeBaglantidaBelirsizlik()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null],
            ["tst301", "Sentetik Seçmeli 2", null, 2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.Dersler.Ad, 4, S.DersKodu, "birden fazla kez geçiyor (ilki satır 3)");
        HataVar(bildirimler, S.HavuzDersleri.Ad, 2, S.DersKodu, "belirsiz");
    }

    [Fact]
    public void TekrarlananHavuzKodu_HataVeBaslantilardaBelirsizlik()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Havuzlar(["HVZ-T", "Sentetik Havuz", "Teknik"], ["hvz-t", "Başka Havuz", "Sosyal"])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.SecmeliHavuzlar.Ad, 3, S.HavuzKodu, "birden fazla kez geçiyor (ilki satır 2)");
        HataVar(bildirimler, S.SecimKurallari.Ad, 2, S.HavuzKodu, "belirsiz");
        HataVar(bildirimler, S.HavuzDersleri.Ad, 2, S.HavuzKodu, "belirsiz");
    }

    [Fact]
    public void BilinmeyenHavuzaBasvuruHatadir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Kurallar(["HVZ-X", 5, 1, null, null, null]), Baglantilar(["HVZ-X", "TST301"])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.SecimKurallari.Ad, 2, S.HavuzKodu, "'HVZ-X' havuz kodu 'Seçmeli Havuzlar' sayfasında bulunamadı");
        HataVar(bildirimler, S.HavuzDersleri.Ad, 2, S.HavuzKodu, "bulunamadı");
        // Bağlantının havuzu geçersiz olsa da ders bağlanmış sayılır: zincirleme "havuza bağlanmamış" hatası yok.
        Assert.DoesNotContain(bildirimler.Hatalar, h => h.Sayfa == S.Dersler.Ad);
    }

    [Fact]
    public void HataliDersSatirinaBaglanti_KodOkunuyorsaZincirlemeHataUretmez()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
            ["TST301", "Sentetik Seçmeli", null, -2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.Null(sonuc);
        var hata = Assert.Single(bildirimler.Hatalar);
        Assert.Equal((S.Dersler.Ad, 3, S.Kredi), (hata.Sayfa, hata.Satir, hata.Sutun));
    }

    [Theory]
    [InlineData("Zorunlu")]
    [InlineData("Ortak zorunlu")]
    public void ZorunluDersHavuzaBaglanamaz(string tur)
    {
        var (sonuc, bildirimler) = Dogrula(Ile(
            Dersler(
                ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", tur, "Açılıyor", null, null],
                ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null]),
            Baglantilar(["HVZ-T", "TST301"], ["HVZ-T", "TST101"])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.HavuzDersleri.Ad, 3, S.DersKodu, "seçmeli bir ders değil");
    }

    [Fact]
    public void SecmeliDersHavuzaBaglanmalidir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", null, null],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null],
            ["TST302", "Sentetik Seçmeli 2", null, 2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.Dersler.Ad, 4, S.DersKodu, "hiçbir havuza bağlanmamış");
    }

    [Fact]
    public void AyniHavuzDersCiftiTekrarlanamaz()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Baglantilar(["HVZ-T", "TST301"], ["hvz-t", "tst301"])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.HavuzDersleri.Ad, 3, S.DersKodu, "birden fazla kez bağlanmış (ilki satır 2)");
    }

    [Fact]
    public void SecmeliDersBirdenFazlaHavuzdaOlabilir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(
            Havuzlar(["HVZ-T", "Sentetik Havuz", "Teknik"], ["HVZ-S", "Sentetik Sosyal", "sosyal"]),
            Kurallar(["HVZ-T", 5, 1, null, null, null], ["HVZ-S", 6, 1, null, null, null]),
            Baglantilar(["HVZ-T", "TST301"], ["HVZ-S", "TST301"])));

        Assert.Empty(bildirimler.Tumu);
        Assert.Equal(2, sonuc!.HavuzDersleri.Count);
        Assert.Equal(2, sonuc.Havuzlar[1].HavuzTuruId);
    }

    [Fact]
    public void BosHavuz_UyariVerirAmaAktarimiEngellemez()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Havuzlar(["HVZ-T", "Sentetik Havuz", "Teknik"], ["HVZ-B", "Boş Havuz", "Teknik"])));

        Assert.NotNull(sonuc);
        Assert.Empty(bildirimler.Hatalar);
        Assert.Equal(2, bildirimler.Uyarilar.Count(u => u.Sayfa == S.SecmeliHavuzlar.Ad && u.Satir == 3));
    }

    // ---- Seçim kuralları ----

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 0)]
    [InlineData(9, 1)]
    [InlineData(256, 1)]
    [InlineData(5, 256)]
    public void SecimKuraliYariyilVeSecimSayisiAraligi(int yariyil, int secimSayisi)
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Kurallar(["HVZ-T", yariyil, secimSayisi, null, null, null])));

        Assert.Null(sonuc);
        Assert.Single(bildirimler.Hatalar);
    }

    [Fact]
    public void YuvaDegerleriYalnizcaSaklanir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Kurallar(["HVZ-T", 5, 2, "3,0", 4.5, null])));

        Assert.Empty(bildirimler.Tumu);
        Assert.Equal(new AktarilacakSecimKurali("HVZ-T", 5, 2, 3m, 4.5m, 1), sonuc!.SecimKurallari[0]);
    }

    [Fact]
    public void AyniHavuzdaAyniYariyilIcinBirdenFazlaKuralOlabilir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Kurallar(["HVZ-T", 5, 1, null, null, null], ["HVZ-T", 5, 2, null, null, null])));

        Assert.Empty(bildirimler.Tumu);
        Assert.Equal(2, sonuc!.SecimKurallari.Count);
    }

    // ---- Sıra ----

    [Fact]
    public void KuralSirasiBossa_BosSatirlarAtlanarakSatirSirasiVerilir()
    {
        var (sonuc, _) = Dogrula(Ile(Kurallar(
            ["HVZ-T", 5, 1, null, null, null],
            null, // Excel'de tamamen boş satır
            ["HVZ-T", 6, 1, null, null, null])));

        Assert.Equal([1, 2], sonuc!.SecimKurallari.Select(k => k.Sira));
    }

    [Fact]
    public void KuralSirasiDoluysaKullanilir()
    {
        var (sonuc, _) = Dogrula(Ile(Kurallar(["HVZ-T", 5, 1, null, null, 7], ["HVZ-T", 6, 1, null, null, 3])));

        Assert.Equal([7, 3], sonuc!.SecimKurallari.Select(k => k.Sira));
    }

    [Fact]
    public void KuralSirasi_AyniHavuzVeYariyildaTekrarlanamaz_BaskaYariyildaOlabilir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Kurallar(
            ["HVZ-T", 5, 1, null, null, 1],
            ["HVZ-T", 6, 1, null, null, 1],
            ["hvz-t", 5, 1, null, null, 1])));

        Assert.Null(sonuc);
        var hata = Assert.Single(bildirimler.Hatalar);
        Assert.Equal((4, S.Sira), (hata.Satir, hata.Sutun));
        Assert.Contains("(satır 2)", hata.Mesaj);
    }

    [Fact]
    public void DersSirasiBossaNullKalir_DoluysaKullanilir()
    {
        var (bos, _) = Dogrula(GecerliSayfalar());
        var (dolu, _) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", 2, null],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, 1, null])));

        Assert.All(bos!.Dersler, d => Assert.Null(d.Sira));
        Assert.Equal([2, 1], dolu!.Dersler.Select(d => d.Sira));
    }

    [Fact]
    public void DersSirasiTekrarlanamaz()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", 1, null],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, 1, null])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.Dersler.Ad, 3, S.Sira, "(satır 2)");
    }

    [Fact]
    public void KismenDoluSira_HerBosSatirHatadir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(
            Dersler(
                ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", "Açılıyor", 1, null],
                ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null]),
            Kurallar(["HVZ-T", 5, 1, null, null, null], ["HVZ-T", 6, 1, null, null, 2])));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.Dersler.Ad, 3, S.Sira, "bazı satırlarda dolu");
        HataVar(bildirimler, S.SecimKurallari.Ad, 2, S.Sira, "bazı satırlarda dolu");
        Assert.Equal(2, bildirimler.Hatalar.Count());
    }

    // ---- Yaz okulu yılı ----

    [Fact]
    public void YazOkuluDurumuVarsaYilZorunludur()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(MufredatSayfasi((S.MufredatAdiAlani, "TEST MÜFREDATI (sentetik)"))));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.MufredatSayfasi, null, S.YazOkuluYiliAlani, "boş bırakılamaz");
    }

    [Fact]
    public void YazOkuluYiliBosDegerliSatirdaysaHataSatiriGosterir()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(MufredatSayfasi(
            (S.MufredatAdiAlani, "TEST MÜFREDATI (sentetik)"), (S.YazOkuluYiliAlani, null))));

        Assert.Null(sonuc);
        HataVar(bildirimler, S.MufredatSayfasi, 3, S.YazOkuluYiliAlani, "boş bırakılamaz");
    }

    [Fact]
    public void YilVarAmaYazOkuluDurumuYoksaUyari()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(Dersler(
            ["TST101", "Sentetik Ders", 1, 3, 5, "Türkçe", "Zorunlu", null, null, null],
            ["TST301", "Sentetik Seçmeli", null, 2, 4, "İngilizce", "Seçmeli", null, null, null])));

        Assert.NotNull(sonuc);
        var uyari = Assert.Single(bildirimler.Uyarilar);
        Assert.Equal((S.MufredatSayfasi, 3, S.YazOkuluYiliAlani), (uyari.Sayfa, uyari.Satir, uyari.Sutun));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32768)] // smallint
    public void YazOkuluYiliAraligiDisindaHatadir(int yil)
    {
        var (sonuc, bildirimler) = Dogrula(Ile(MufredatSayfasi(
            (S.MufredatAdiAlani, "TEST MÜFREDATI (sentetik)"), (S.YazOkuluYiliAlani, yil))));

        Assert.Null(sonuc);
        var hata = Assert.Single(bildirimler.Hatalar);
        Assert.Equal(S.YazOkuluYiliAlani, hata.Sutun);
    }

    [Fact]
    public void YazOkuluYiliUstSiniriYoktur()
    {
        var (sonuc, bildirimler) = Dogrula(Ile(MufredatSayfasi(
            (S.MufredatAdiAlani, "TEST MÜFREDATI (sentetik)"), (S.YazOkuluYiliAlani, "2150"))));

        Assert.Empty(bildirimler.Tumu);
        Assert.Equal((short)2150, sonuc!.YazOkuluYili);
    }
}
