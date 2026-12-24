using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;

namespace Intibak.Tests.Komisyon;

// Sentetik eşleştirme verisi; ders kodları ve AKTS değerleri gerçek değildir.
public class IntibakKurallariTestleri
{
    private static KaynakDers K(int id, HarfNotu not = HarfNotu.BB, decimal? akts = 6, byte? saat = null) => new(id, $"KYN{id}", not, akts, saat);

    // saat: bölüm dersinin teorik + uygulama saati (R8); null = saat bilgisi eksik.
    private static HedefDers H(int id, decimal akts = 6, DersTuru tur = DersTuru.Zorunlu, int? saat = 4) => new(id, $"BLM{id}", akts, tur, saat);

    // Ortak zorunlu hedef (SÜ-Y Md. 7/1).
    private static HedefDers Oz(int id, decimal akts = 6, int? saat = 4) => H(id, akts, DersTuru.OrtakZorunlu, saat);

    // AKTS'si olmayan, haftalık saati verilen kaynak (R8).
    private static KaynakDers Ks(int id, byte? saat, HarfNotu not = HarfNotu.BB) => K(id, not, akts: null, saat: saat);

    private static DegerlendirmeSatiri S(KaynakDers[] kaynaklar, HedefDers[] hedefler, MuafiyetKarari? karar = null) =>
        new(kaynaklar, hedefler, karar);

    // Hedef AKTS'si verilen tek bir 1:1 muaf satırı (muaf AKTS'yi istenen değere getirmek için).
    private static DegerlendirmeSatiri MuafSatir(int id, decimal akts, MuafiyetKarari karar = MuafiyetKarari.BB) =>
        S([K(id, akts: akts)], [H(id, akts)], karar);

    private static TamamlamaGirdisi Girdi(IReadOnlyList<DegerlendirmeSatiri> satirlar, GirisTuru? kayit = GirisTuru.Yks,
        byte? elleSinif = null, byte? yariyil = 1, BasvuruDurumu durum = BasvuruDurumu.Inceleniyor, decimal programAkts = 240,
        IReadOnlyList<KaynakDers>? talep = null) =>
        new(durum, talep ?? satirlar.SelectMany(s => s.Kaynaklar).DistinctBy(k => k.TranskriptDersiId).ToList(),
            satirlar, programAkts, kayit, elleSinif, yariyil);

    // ---- Karar enum'u ----

    [Fact]
    public void MuafiyetKarari_SayisalDegerleri_DegismemisOlmali()
    {
        Assert.Equal(1, (byte)MuafiyetKarari.AA);
        Assert.Equal(2, (byte)MuafiyetKarari.BA);
        Assert.Equal(3, (byte)MuafiyetKarari.BB);
        Assert.Equal(4, (byte)MuafiyetKarari.CB);
        Assert.Equal(5, (byte)MuafiyetKarari.CC);
        Assert.Equal(6, (byte)MuafiyetKarari.M);
        Assert.Equal(7, (byte)MuafiyetKarari.MuafDegil);
        Assert.Equal(7, Enum.GetValues<MuafiyetKarari>().Length); // M, 6 değerini taşır; ek değer yok (R6)
    }

    [Theory]
    [InlineData(MuafiyetKarari.AA, "AA")]
    [InlineData(MuafiyetKarari.BA, "BA")]
    [InlineData(MuafiyetKarari.BB, "BB")]
    [InlineData(MuafiyetKarari.CB, "CB")]
    [InlineData(MuafiyetKarari.CC, "CC")]
    [InlineData(MuafiyetKarari.M, "M")] // SÜ-Y Md. 8/8; açıklama eklenip eklenmeyeceği A6'ya bağlı
    [InlineData(MuafiyetKarari.MuafDegil, "Muaf değil")]
    public void KararAdiYonergedekiAdiVerir(MuafiyetKarari karar, string beklenen)
    {
        Assert.Equal(beklenen, IntibakKurallari.KararAdi(karar));
    }

    [Fact]
    public void KararAdiButunTanimliKararlariKapsar_TanimsizKarardaHataVerir()
    {
        foreach (var karar in Enum.GetValues<MuafiyetKarari>()) Assert.False(string.IsNullOrWhiteSpace(IntibakKurallari.KararAdi(karar)));
        Assert.Throws<ArgumentOutOfRangeException>(() => IntibakKurallari.KararAdi((MuafiyetKarari)99));
    }

    [Fact]
    public void MuafAdliKararKalmadi() // R6: "MUAF" adı kaldırıldı; görünen adlarda da geçmez
    {
        Assert.DoesNotContain("Muaf", Enum.GetNames<MuafiyetKarari>());
        Assert.DoesNotContain(Enum.GetValues<MuafiyetKarari>(), k => IntibakKurallari.KararAdi(k) == "MUAF");
    }

    // ---- Eşleştirme biçimi ----

    [Theory]
    [InlineData(1, 1, EslestirmeBicimi.BirBir)]
    [InlineData(1, 2, EslestirmeBicimi.BirIki)]
    [InlineData(2, 1, EslestirmeBicimi.CokBir)]
    [InlineData(5, 1, EslestirmeBicimi.CokBir)] // N:1'de kaynak sayısına sınır yok
    [InlineData(1, 0, EslestirmeBicimi.BirSifir)]
    [InlineData(0, 1, EslestirmeBicimi.Gecersiz)]
    [InlineData(0, 0, EslestirmeBicimi.Gecersiz)]
    [InlineData(1, 3, EslestirmeBicimi.Gecersiz)]
    [InlineData(2, 2, EslestirmeBicimi.Gecersiz)]
    [InlineData(2, 0, EslestirmeBicimi.Gecersiz)]
    public void BicimKaynakVeHedefSayisindanBelirlenir(int kaynak, int hedef, EslestirmeBicimi beklenen)
    {
        var satir = S(Enumerable.Range(1, kaynak).Select(i => K(i)).ToArray(), Enumerable.Range(1, hedef).Select(i => H(i)).ToArray());
        Assert.Equal(beklenen, IntibakKurallari.Bicim(satir));
    }

    [Fact]
    public void KarsiligiOlmayanDersYalnizcaMuafDegilAlabilir()
    {
        Assert.True(IntibakKurallari.KararIzinliMi(EslestirmeBicimi.BirSifir, MuafiyetKarari.MuafDegil));
        Assert.All(Enum.GetValues<MuafiyetKarari>().Where(k => k != MuafiyetKarari.MuafDegil),
            k => Assert.False(IntibakKurallari.KararIzinliMi(EslestirmeBicimi.BirSifir, k)));
    }

    [Fact]
    public void GecersizBicimdeHicbirKararIzinliDegil_HedefliBicimlerdeHepsiIzinli()
    {
        foreach (var k in Enum.GetValues<MuafiyetKarari>())
        {
            Assert.False(IntibakKurallari.KararIzinliMi(EslestirmeBicimi.Gecersiz, k));
            Assert.True(IntibakKurallari.KararIzinliMi(EslestirmeBicimi.BirBir, k));
            Assert.True(IntibakKurallari.KararIzinliMi(EslestirmeBicimi.BirIki, k));
            Assert.True(IntibakKurallari.KararIzinliMi(EslestirmeBicimi.CokBir, k));
        }
    }

    // ---- Uyarılar ----

    [Fact]
    public void SorunYoksaUyariYok()
    {
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, HarfNotu.CC, 6)], [H(1, 6)])));
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, HarfNotu.NotsuzBasarili, 7)], [H(1, 6)]))); // fazla AKTS sorun değil
    }

    [Theory]
    [InlineData(HarfNotu.DC)]
    [InlineData(HarfNotu.FF)]
    [InlineData(HarfNotu.F)]
    public void CcAltindakiNotUyariVerir(HarfNotu not)
    {
        var uyari = Assert.Single(IntibakKurallari.Uyarilar(S([K(1, not)], [H(1)])));
        Assert.Equal($"KYN1: not {not}, CC altında", uyari);
    }

    // SÜ-Y Md. 8/3: 1:1'de kaynak AKTS ≥ hedef AKTS − 1.

    [Fact]
    public void BireBirdeAktsToleransiBirdir() => Assert.Equal(1m, IntibakKurallari.AktsToleransi);

    [Theory]
    [InlineData("7")]    // fazla AKTS sorun değil
    [InlineData("6")]    // eşit
    [InlineData("5.5")]  // 0,5 eksik
    [InlineData("5.01")] // 0,99 eksik
    [InlineData("5")]    // tam 1 eksik: sınır dahil
    public void BireBirdeBirAktsEksigeKadarUyariYok(string kaynakAkts) =>
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: decimal.Parse(kaynakAkts, System.Globalization.CultureInfo.InvariantCulture))], [H(1, 6)])));

    [Theory]
    [InlineData("4.99", "AKTS farkı 1,01")]
    [InlineData("4.5", "AKTS farkı 1,5")]
    [InlineData("4", "AKTS farkı 2")]
    public void BireBirdeBirAktsiAsanEksikFarkOlarakBildirilir(string kaynakAkts, string uyari) =>
        Assert.Equal([uyari], IntibakKurallari.Uyarilar(S([K(1, akts: decimal.Parse(kaynakAkts, System.Globalization.CultureInfo.InvariantCulture))], [H(1, 6)])));

    [Fact]
    public void CokBirdeAktsToplamiHedefleKarsilastirilir()
    {
        Assert.Equal(["AKTS toplamı 4, hedef 6"], IntibakKurallari.Uyarilar(S([K(1, akts: 2), K(2, akts: 2)], [H(1, 6)])));
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 3), K(2, akts: 3)], [H(1, 6)])));
    }

    [Fact]
    public void CokBirdeToleransYoktur() // SÜ-Y Md. 8/4: toplam hedefe eşit veya yüksek olmalı
    {
        Assert.Equal(["AKTS toplamı 5,5, hedef 6"], IntibakKurallari.Uyarilar(S([K(1, akts: 3), K(2, akts: 2.5m)], [H(1, 6)])));
        Assert.Equal(["AKTS toplamı 5, hedef 6"], IntibakKurallari.Uyarilar(S([K(1, akts: 2.5m), K(2, akts: 2.5m)], [H(1, 6)])));
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 3), K(2, akts: 3.5m)], [H(1, 6)])));
    }

    [Fact]
    public void BirIkideKaynakAktsIkiHedefinToplamiylaKarsilastirilir()
    {
        Assert.Equal(["AKTS farkı 3"], IntibakKurallari.Uyarilar(S([K(1, akts: 9)], [H(1, 6), H(2, 6)])));
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 12)], [H(1, 6), H(2, 6)])));
    }

    [Fact]
    public void BirIkideToleransUygulanmaz() // hesap yönergede tanımlı değil (B6-kararlar A1); mevcut davranış korunur
    {
        Assert.Equal(["AKTS farkı 1"], IntibakKurallari.Uyarilar(S([K(1, akts: 11)], [H(1, 6), H(2, 6)])));
        Assert.Equal(["AKTS farkı 0,5"], IntibakKurallari.Uyarilar(S([K(1, akts: 11.5m)], [H(1, 6), H(2, 6)])));
    }

    // ---- Ortak zorunlu hedef (R4, SÜ-Y Md. 7/1): AKTS'ye bakılmaz, CC koşulu sürer ----

    [Fact]
    public void OrtakZorunluHedefteAktsKarsilastirilmaz()
    {
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 2)], [Oz(1, 6)])));                 // 1:1, toleransın çok üstünde eksik
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 1), K(2, akts: 1)], [Oz(1, 6)])));  // N:1
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 2)], [Oz(1, 4), Oz(2, 4)])));       // 1:2, iki hedef de ortak zorunlu
    }

    [Fact]
    public void OrtakZorunluHedefteTranskriptteAktsYoksaUyariVerilmez() // AKTS'ye bakılmadığı için eksikliği de sorun değildir
    {
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: null)], [Oz(1, 6)])));
    }

    [Theory]
    [InlineData(HarfNotu.DC)]
    [InlineData(HarfNotu.FF)]
    [InlineData(HarfNotu.F)]
    public void OrtakZorunluHedefteCcAltiUyarisiSurer(HarfNotu not)
    {
        Assert.Equal([$"KYN1: not {not}, CC altında"], IntibakKurallari.Uyarilar(S([K(1, not, 2)], [Oz(1, 6)])));
    }

    [Theory]
    [InlineData(DersTuru.Zorunlu)]
    [InlineData(DersTuru.Secmeli)]
    public void HedeflerdenBiriOrtakZorunluDegilseAktsKarsilastirilir(DersTuru digerTur)
    {
        Assert.Equal(["AKTS farkı 3"], IntibakKurallari.Uyarilar(S([K(1, akts: 9)], [Oz(1, 6), H(2, 6, digerTur)])));
        // R8: AKTS de saat de yoksa uyarı; saat varsa karışık hedefte saat karşılaştırması da yapılır (iki hedef: 4 + 4).
        Assert.Equal(["KYN1: transkriptte AKTS ve haftalık saat yok"], IntibakKurallari.Uyarilar(S([K(1, akts: null)], [Oz(1, 6), H(2, 6, digerTur)])));
        Assert.Equal(["Haftalık saat farkı 2"], IntibakKurallari.Uyarilar(S([Ks(1, 6)], [Oz(1, 6), H(2, 6, digerTur)])));
    }

    [Theory]
    [InlineData(DersTuru.Zorunlu)]
    [InlineData(DersTuru.Secmeli)]
    public void OrtakZorunluOlmayanHedefteAktsKontroluDegismez(DersTuru tur)
    {
        Assert.Equal(["AKTS farkı 2"], IntibakKurallari.Uyarilar(S([K(1, akts: 4)], [H(1, 6, tur)])));
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 5)], [H(1, 6, tur)]))); // 1 AKTS tolerans (R1) sürer
    }

    [Fact]
    public void AktsYoksaUyariVerilir_ToplamKarsilastirilmaz()
    {
        // R8: AKTS ve saat yoksa uyarı; AKTS'li kaynakla birlikte olduğu için karma durum uyarısı da (A11). Toplam yapılmaz.
        var uyarilar = IntibakKurallari.Uyarilar(S([K(1, akts: null), K(2, akts: 1)], [H(1, 6)]));
        Assert.Equal(["KYN1: transkriptte AKTS ve haftalık saat yok", KarmaUyarisi], uyarilar);
    }

    // ---- R8: AKTS'si olmayan derste haftalık ders saati (SÜ-Y Md. 8/3) ----

    private const string KarmaUyarisi =
        "AKTS'si olan ve olmayan dersler birlikte eşleştirildi; AKTS ve haftalık saat birlikte karşılaştırılamaz";

    [Theory]
    [InlineData(4)] // eşit
    [InlineData(5)] // fazla
    [InlineData(10)]
    public void BireBirdeKaynakSaatiHedefeEsitVeyaFazlaysaUyariYok(byte kaynakSaat) =>
        Assert.Empty(IntibakKurallari.Uyarilar(S([Ks(1, kaynakSaat)], [H(1, saat: 4)])));

    [Fact]
    public void BireBirdeKaynakSaatiAzsaUyariVerilir()
    {
        Assert.Equal(["Haftalık saat farkı 1"], IntibakKurallari.Uyarilar(S([Ks(1, 3)], [H(1, saat: 4)])));
        Assert.Equal(["Haftalık saat farkı 3"], IntibakKurallari.Uyarilar(S([Ks(1, 2)], [H(1, saat: 5)])));
    }

    [Fact]
    public void SaatKarsilastirmasindaToleransYoktur() // 1 AKTS toleransı (R1) saate uygulanmaz
    {
        Assert.Equal(["Haftalık saat farkı 1"], IntibakKurallari.Uyarilar(S([Ks(1, 5)], [H(1, saat: 6)])));
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 5, saat: 1)], [H(1, 6, saat: 6)]))); // aynı eksik AKTS'de tolerans içinde
    }

    [Fact]
    public void AktsVarsaSaatKarsilastirilmaz()
    {
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 6, saat: 1)], [H(1, 6, saat: 10)])));     // saat çok az, AKTS yeterli
        Assert.Equal(["AKTS farkı 2"], IntibakKurallari.Uyarilar(S([K(1, akts: 4, saat: 20)], [H(1, 6, saat: 2)]))); // saat fazla, AKTS eksik
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 6)], [H(1, 6, saat: null)])));           // AKTS varken hedef saati gerekmez
    }

    [Fact]
    public void BirIkideHedefSaatleriToplanir()
    {
        Assert.Empty(IntibakKurallari.Uyarilar(S([Ks(1, 7)], [H(1, saat: 4), H(2, saat: 3)])));
        Assert.Equal(["Haftalık saat farkı 1"], IntibakKurallari.Uyarilar(S([Ks(1, 6)], [H(1, saat: 4), H(2, saat: 3)])));
    }

    [Fact]
    public void CokBirdeAktssizKaynaklarinSaatleriToplanir()
    {
        Assert.Empty(IntibakKurallari.Uyarilar(S([Ks(1, 2), Ks(2, 2)], [H(1, saat: 4)])));
        Assert.Equal(["Haftalık saat toplamı 3, hedef 4"], IntibakKurallari.Uyarilar(S([Ks(1, 2), Ks(2, 1)], [H(1, saat: 4)])));
    }

    [Fact]
    public void CokBirdeKarmaAktsDurumundaKarsilastirmaYapilmaz() // A11: AKTS ile saat toplanmaz
    {
        // AKTS'li kaynak tek başına hedefi karşılasa da, saatli kaynak hedefi aşsa da karşılaştırma yapılmaz.
        Assert.Equal([KarmaUyarisi], IntibakKurallari.Uyarilar(S([K(1, akts: 6), Ks(2, 9)], [H(1, 6, saat: 4)])));
        Assert.Equal([KarmaUyarisi], IntibakKurallari.Uyarilar(S([K(1, akts: 1), Ks(2, 1)], [H(1, 6, saat: 4)])));
    }

    [Fact]
    public void AktsVeSaatYoksaUyariVerilir()
    {
        Assert.Equal(["KYN1: transkriptte AKTS ve haftalık saat yok"], IntibakKurallari.Uyarilar(S([Ks(1, null)], [H(1)])));
        // N:1: saati olan kaynak da varsa toplam karşılaştırılamaz; yalnızca eksik ders bildirilir.
        Assert.Equal(["KYN2: transkriptte AKTS ve haftalık saat yok"], IntibakKurallari.Uyarilar(S([Ks(1, 9), Ks(2, null)], [H(1, saat: 4)])));
    }

    [Fact]
    public void OrtakZorunluHedefteSaatKarsilastirilmaz() // SÜ-Y Md. 7/1, R4
    {
        Assert.Empty(IntibakKurallari.Uyarilar(S([Ks(1, 1)], [Oz(1, saat: 6)])));
        Assert.Empty(IntibakKurallari.Uyarilar(S([Ks(1, null)], [Oz(1)])));                // saat de yoksa uyarı yok
        Assert.Empty(IntibakKurallari.Uyarilar(S([Ks(1, 1)], [Oz(1, saat: null)])));       // hedef saati eksik de olsa
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, akts: 2), Ks(2, 1)], [Oz(1)])));    // karma durum da sorun değil
        Assert.Equal(["KYN1: not DC, CC altında"], IntibakKurallari.Uyarilar(S([Ks(1, 1, HarfNotu.DC)], [Oz(1)]))); // CC sürer
    }

    [Fact]
    public void HedefSaatiEksikseKarsilastirmaYapilmazUyariVerilir() // R8 kural 11: hatalı hesap yapılmaz
    {
        Assert.Equal(["BLM1: bölüm dersinin teorik veya uygulama saati eksik; haftalık saat karşılaştırılamaz"],
            IntibakKurallari.Uyarilar(S([Ks(1, 9)], [H(1, saat: null)])));
        // 1:2'de bir hedefin saati eksikse toplam yapılmaz; diğeri tek başına karşılansa da.
        Assert.Equal(["BLM2: bölüm dersinin teorik veya uygulama saati eksik; haftalık saat karşılaştırılamaz"],
            IntibakKurallari.Uyarilar(S([Ks(1, 1)], [H(1, saat: 4), H(2, saat: null)])));
    }

    [Fact]
    public void SaatUyarisiNotOnerisiniEngeller()
    {
        Assert.Equal(MuafiyetKarari.BB, IntibakKurallari.NotOnerisi(S([Ks(1, 4)], [H(1, saat: 4)])));   // uyarı yok → öneri
        Assert.Null(IntibakKurallari.NotOnerisi(S([Ks(1, 3)], [H(1, saat: 4)])));                       // saat eksik
        Assert.Null(IntibakKurallari.NotOnerisi(S([Ks(1, null)], [H(1)])));                             // AKTS ve saat yok
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, akts: 6), Ks(2, 4)], [H(1, saat: 4)])));       // karma (A11)
        Assert.Null(IntibakKurallari.NotOnerisi(S([Ks(1, 4)], [H(1, saat: null)])));                    // hedef saati eksik
    }

    [Fact]
    public void SaatUyarisiKarariTamamlamayiEngellemez() // AKTS uyarılarıyla aynı; engel niteliği U1'e bağlı
    {
        DegerlendirmeSatiri[] satirlar =
        [
            S([Ks(1, 3)], [H(1, saat: 4)], MuafiyetKarari.BB),                     // saat eksik
            S([K(2, akts: 6), Ks(3, 4)], [H(2, saat: 4)], MuafiyetKarari.BB),     // karma
            S([Ks(4, null)], [H(3)], MuafiyetKarari.BB),                           // AKTS ve saat yok
            S([Ks(5, 4)], [H(4, saat: null)], MuafiyetKarari.BB),                  // hedef saati eksik
        ];
        Assert.All(satirlar, s => Assert.NotEmpty(IntibakKurallari.Uyarilar(s)));
        var sonuc = IntibakKurallari.Tamamla(Girdi(satirlar));
        Assert.True(sonuc.Tamamlanabilir, string.Join(" | ", sonuc.Engeller));
    }

    [Fact]
    public void KarsiligiOlmayanVeGecersizSatirdaUyariUretilmez()
    {
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, HarfNotu.DC, null)], [])));
        Assert.Empty(IntibakKurallari.Uyarilar(S([K(1, HarfNotu.DC)], [H(1), H(2), H(3)])));
    }

    // ---- Not önerisi ----

    [Theory]
    [InlineData(HarfNotu.AA, MuafiyetKarari.AA)]
    [InlineData(HarfNotu.BA, MuafiyetKarari.BA)]
    [InlineData(HarfNotu.BB, MuafiyetKarari.BB)]
    [InlineData(HarfNotu.CB, MuafiyetKarari.CB)]
    [InlineData(HarfNotu.CC, MuafiyetKarari.CC)]
    [InlineData(HarfNotu.NotsuzBasarili, MuafiyetKarari.M)]
    public void TekKaynaktaDersinNotuOnerilir(HarfNotu not, MuafiyetKarari beklenen)
    {
        Assert.Equal(beklenen, IntibakKurallari.NotOnerisi(S([K(1, not)], [H(1)])));
        Assert.Equal(beklenen, IntibakKurallari.NotOnerisi(S([K(1, not, 12)], [H(1), H(2)]))); // 1:2'de de aynı öneri
    }

    [Fact]
    public void BireBirdeToleransIcindekiEksikNotOnerisiniEngellemez()
    {
        Assert.Equal(MuafiyetKarari.AA, IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 5)], [H(1, 6)])));    // 1 eksik
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 4.99m)], [H(1, 6)])));                    // 1,01 eksik
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 11)], [H(1, 6), H(2, 6)])));              // 1:2 toleranssız
    }

    [Fact]
    public void OrtakZorunluHedefteAktsEksigiNotOnerisiniEngellemez()
    {
        Assert.Equal(MuafiyetKarari.AA, IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 2)], [Oz(1, 6)])));
        Assert.Equal(MuafiyetKarari.BB, IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.BB, null)], [Oz(1, 6)])));
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.DC, 6)], [Oz(1, 6)])));                // CC altı: öneri yok
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 2)], [Oz(1, 6), H(2, 6)])));       // karışık: AKTS kontrolü sürer
    }

    [Fact]
    public void CokBirdeEnYuksekKaynakNotuOnerilir()
    {
        Assert.Equal(MuafiyetKarari.BA, IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.CC, 3), K(2, HarfNotu.BA, 3), K(3, HarfNotu.CB, 3)], [H(1, 6)])));
    }

    [Fact]
    public void CokBirdeNotsuzVeHarfliKarisiksaHarfNotlularinEnYuksegiOnerilir()
    {
        Assert.Equal(MuafiyetKarari.CB, IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.NotsuzBasarili, 3), K(2, HarfNotu.CB, 3)], [H(1, 6)])));
    }

    [Fact]
    public void CokBirdeHepsiNotsuzBasariliysaMOnerilir()
    {
        Assert.Equal(MuafiyetKarari.M, IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.NotsuzBasarili, 3), K(2, HarfNotu.NotsuzBasarili, 3)], [H(1, 6)])));
    }

    [Fact]
    public void KarsiligiOlmayanDersteNotOnerisiYok()
    {
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA)], [])));
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.NotsuzBasarili)], [])));
    }

    [Fact]
    public void KararDoluysaNotOnerisiYok()
    {
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA)], [H(1)], MuafiyetKarari.CC)));
    }

    [Fact]
    public void UyariVarsaNotOnerisiYok()
    {
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.DC)], [H(1)])));                       // not CC altında
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 4)], [H(1, 6)])));                  // AKTS eksik
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, null)], [H(1, 6)])));               // AKTS yok
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 3), K(2, HarfNotu.DC, 3)], [H(1, 6)]))); // N:1'de tek kaynak yeter
    }

    [Fact]
    public void GecersizEslestirmedeNotOnerisiYok()
    {
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 30)], [H(1), H(2), H(3)])));
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA), K(2, HarfNotu.AA)], [H(1, 3), H(2, 3)])));
    }

    // ---- Muaf AKTS ----

    [Fact]
    public void MuafAktsBolumDersininAktsSinidanHesaplanir()
    {
        var satirlar = new[]
        {
            S([K(1, akts: 10)], [H(1, 6)], MuafiyetKarari.BB),               // kaynağın 10'u değil, hedefin 6'sı
            S([K(2, akts: 12)], [H(2, 5), H(3, 4.5m)], MuafiyetKarari.M), // 1:2: iki hedefin toplamı
            S([K(3, akts: 3), K(4, akts: 3)], [H(4, 5)], MuafiyetKarari.CC), // N:1
            S([K(5)], [H(5, 7)], MuafiyetKarari.MuafDegil),                  // sayılmaz
            S([K(6)], [H(6, 8)]),                                            // kararsız: sayılmaz
            S([K(7)], [], MuafiyetKarari.MuafDegil),                         // karşılığı yok
        };
        Assert.Equal(20.5m, IntibakKurallari.MuafAkts(satirlar));
    }

    // ---- %50 sınırı ----

    [Fact]
    public void MuafiyetSiniriProgramAktsininYarisidir_AfIleGelendeYoktur()
    {
        Assert.Equal(120m, IntibakKurallari.MuafiyetSiniri(240, GirisTuru.Yks));
        Assert.Equal(120m, IntibakKurallari.MuafiyetSiniri(240, GirisTuru.KurumlarArasiYatayGecis));
        Assert.Null(IntibakKurallari.MuafiyetSiniri(240, GirisTuru.Af));
        Assert.Throws<ArgumentOutOfRangeException>(() => IntibakKurallari.MuafiyetSiniri(0, GirisTuru.Yks));
    }

    // ---- Sınıf ve yarıyıl ----

    [Theory]
    [InlineData("0", (byte)1)]
    [InlineData("40", (byte)1)]
    [InlineData("40.01", (byte)2)]
    [InlineData("40.5", (byte)2)] // yuvarlanmaz
    [InlineData("41", (byte)2)]
    [InlineData("80", (byte)2)]
    [InlineData("80.5", (byte)3)]
    [InlineData("81", (byte)3)]
    [InlineData("120", (byte)3)]
    public void SinifMuafAktsAraligindanHesaplanir(string akts, byte beklenen)
    {
        Assert.Equal(beklenen, IntibakKurallari.HesaplananSinif(decimal.Parse(akts, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData("120.01")]
    [InlineData("121")]
    [InlineData("200")]
    public void YuzYirmiUzerindeSinifHesaplanmaz(string akts)
    {
        Assert.Null(IntibakKurallari.HesaplananSinif(decimal.Parse(akts, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void NegatifMuafAktsHatadir()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IntibakKurallari.HesaplananSinif(-0.01m));
    }

    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(2, 3, 4)]
    [InlineData(3, 5, 6)]
    [InlineData(4, 7, 8)]
    public void SinifinIkiYariyiliGosterilir(byte sinif, byte guz, byte bahar)
    {
        Assert.Equal((guz, bahar), IntibakKurallari.SinifinYariyillari(sinif));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void SinifBirIleDortArasindaOlmali(byte sinif)
    {
        Assert.False(IntibakKurallari.SinifGecerliMi(sinif));
        Assert.Throws<ArgumentOutOfRangeException>(() => IntibakKurallari.SinifinYariyillari(sinif));
    }

    // ---- Kararı tamamla ----

    [Fact]
    public void EksiksizDegerlendirmeTamamlanirVeSonucDoner()
    {
        var satirlar = new[]
        {
            MuafSatir(1, 30),
            S([K(2, akts: 12)], [H(2, 6), H(3, 6)], MuafiyetKarari.M),
            S([K(4, akts: 3), K(5, akts: 3)], [H(4, 6)], MuafiyetKarari.CC),
            S([K(6)], [], MuafiyetKarari.MuafDegil),
            S([K(7)], [H(7)], MuafiyetKarari.MuafDegil),
        };

        var sonuc = IntibakKurallari.Tamamla(Girdi(satirlar, yariyil: 3));

        Assert.True(sonuc.Tamamlanabilir);
        Assert.Equal(new IntibakSonucu(48m, 2, false, 3, 120m), sonuc.Sonuc);
    }

    [Fact]
    public void KarariVerilmemisSatirVarkenTamamlanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 6), S([K(2)], [H(2)])]));

        Assert.False(sonuc.Tamamlanabilir);
        Assert.Null(sonuc.Sonuc);
        Assert.Contains("KYN2 → BLM2: karar verilmemiş.", sonuc.Engeller);
    }

    [Fact]
    public void TalepEdilenHerDersBirSatirdaOlmali()
    {
        var talep = new[] { K(1), K(2) };
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 6)], talep: talep));

        Assert.Contains("KYN2: eşleştirilmedi ve “Muaf değil” olarak kapatılmadı.", sonuc.Engeller);
    }

    [Fact]
    public void TalepEdilenDersYoksaTamamlanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([], talep: []));
        Assert.Contains("Muafiyet talep edilen ders yok.", sonuc.Engeller);
    }

    [Fact]
    public void KaynakDersIkiSatirdaKullanilamaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 6), S([K(1)], [H(2)], MuafiyetKarari.CC)]));
        Assert.Contains("KYN1: birden fazla eşleştirmede kullanılmış.", sonuc.Engeller);
    }

    [Fact]
    public void HedefDersIkiSatirdaKullanilamaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([S([K(1)], [H(9)], MuafiyetKarari.BB), S([K(2)], [H(9)], MuafiyetKarari.BB)]));
        Assert.Contains("BLM9: bölüm dersi birden fazla eşleştirmede kullanılmış.", sonuc.Engeller);
    }

    [Fact]
    public void KaynakYalnizcaTalepEdilenDersOlabilir()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 6), MuafSatir(2, 6)], talep: [K(1)]));
        Assert.Contains("KYN2: öğrencinin muafiyet talep ettiği dersler arasında değil.", sonuc.Engeller);
    }

    [Fact]
    public void GecersizEslestirmeVarkenTamamlanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([S([K(1), K(2)], [H(1), H(2)], MuafiyetKarari.BB)]));
        Assert.Contains(sonuc.Engeller, e => e.StartsWith("KYN1 + KYN2 → BLM1 + BLM2: geçersiz eşleştirme (2 ders → 2 ders)"));
    }

    [Fact]
    public void KarsiligiOlmayanDersMuafKararlaKapatilamaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([S([K(1)], [], MuafiyetKarari.M)]));
        Assert.Contains("KYN1 → karşılığı yok: karşılığı olmayan ders yalnızca “Muaf değil” olarak kapatılır.", sonuc.Engeller);
    }

    [Fact]
    public void YalnizcaKarsiligiOlmayanDerslerleSifirAktsBirinciSinifOlur()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([S([K(1)], [], MuafiyetKarari.MuafDegil)]));
        Assert.Equal(new IntibakSonucu(0m, 1, false, 1, 120m), sonuc.Sonuc);
    }

    // %50 sınırı: tam karşılanması serbest, aşılması engel.

    [Fact]
    public void YuzdeElliTamKarsilanirsaTamamlanir()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 60), MuafSatir(2, 60)], yariyil: 5));
        Assert.True(sonuc.Tamamlanabilir);
        Assert.Equal(new IntibakSonucu(120m, 3, false, 5, 120m), sonuc.Sonuc);
    }

    [Fact]
    public void YuzdeElliAsilirsaTamamlanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 60), MuafSatir(2, 60.5m)], elleSinif: 3, yariyil: 5));

        Assert.False(sonuc.Tamamlanabilir);
        Assert.Contains("Muaf AKTS (120,5) program AKTS'sinin %50'sini (120) aşıyor.", sonuc.Engeller);
    }

    [Fact]
    public void SinirProgramAktsindenHesaplanir()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 31)], programAkts: 60, yariyil: 1));
        Assert.Contains("Muaf AKTS (31) program AKTS'sinin %50'sini (30) aşıyor.", sonuc.Engeller);
    }

    [Fact]
    public void OgrenciAffiylaGelendeYuzdeElliUygulanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 60), MuafSatir(2, 40)], kayit: GirisTuru.Af, elleSinif: null, yariyil: 6));

        Assert.True(sonuc.Tamamlanabilir);
        Assert.Equal(new IntibakSonucu(100m, 3, false, 6, null), sonuc.Sonuc);
    }

    [Fact]
    public void KayitSekliBilinmiyorsaTamamlanmaz_AfIstisnasiUygulanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 10)], kayit: null));

        Assert.False(sonuc.Tamamlanabilir);
        Assert.Contains("Kayıt şekli bilinmiyor; öğrenci affı istisnası ve %50 sınırı belirlenemez.", sonuc.Engeller);
        Assert.DoesNotContain(sonuc.Engeller, e => e.Contains("aşıyor"));
    }

    // ---- %50 aşımında en yüksek nottan belirleme önerisi (R5, SÜ-Y Md. 7/4) ----
    // Kararlar: sıralama kaynak notuyla; ilk sığmayan derste durulur (K2-b); M satırları yerleştirilmez (K1-c); eşit notlu
    // kesim grubu komisyona bırakılır (A5). Öneri yalnızca bilgidir, kendiliğinden uygulanmaz; %50 engeli tek yetkilidir.
    // Oneri(sınır, ...) program AKTS'sini 2 × sınır verir; SatirNo, satırın girdideki sırasıdır (0'dan).

    private static readonly (YuzdeElliDurumu, KomisyonBelirlemeSebebi?) Kal = (YuzdeElliDurumu.Kalir, null);
    private static readonly (YuzdeElliDurumu, KomisyonBelirlemeSebebi?) Cik = (YuzdeElliDurumu.MuafDegilOnerilir, null);
    private static readonly (YuzdeElliDurumu, KomisyonBelirlemeSebebi?) Esit = (YuzdeElliDurumu.KomisyonBelirler, KomisyonBelirlemeSebebi.EsitNot);
    private static readonly (YuzdeElliDurumu, KomisyonBelirlemeSebebi?) Mn = (YuzdeElliDurumu.KomisyonBelirler, KomisyonBelirlemeSebebi.MNotu);
    private static readonly (YuzdeElliDurumu, KomisyonBelirlemeSebebi?) MBagli = (YuzdeElliDurumu.KomisyonBelirler, KomisyonBelirlemeSebebi.MSatirlarininYerineBagli);

    private static MuafiyetKarari KararOf(HarfNotu not) =>
        not == HarfNotu.NotsuzBasarili ? MuafiyetKarari.M : (MuafiyetKarari)(byte)not; // AA–CC sayısal olarak aynı

    // Tek kaynaklı 1:1 muaf satırı: kaynak notu ve hedef AKTS'si; karar kaynak notudur.
    private static DegerlendirmeSatiri Ns(int id, HarfNotu not, decimal akts) => S([K(id, not)], [H(id, akts)], KararOf(not));

    private static YuzdeElliOnerisi? Oneri(decimal sinir, params DegerlendirmeSatiri[] satirlar) =>
        IntibakKurallari.YuzdeElliOnerisiUret(Girdi(satirlar, programAkts: sinir * 2));

    private static (YuzdeElliDurumu, KomisyonBelirlemeSebebi?)[] Durumlar(YuzdeElliOnerisi? oneri)
    {
        Assert.NotNull(oneri);
        return oneri.Satirlar.OrderBy(s => s.SatirNo).Select(s => (s.Durum, s.Sebep)).ToArray();
    }

    // Öneriyi uygular: "Muaf değil önerilir" satırları ve komisyonun tutmadığı "Komisyon belirler" satırları "Muaf değil" olur.
    private static DegerlendirmeSatiri[] Uygula(IReadOnlyList<DegerlendirmeSatiri> satirlar, YuzdeElliOnerisi oneri,
        Func<int, bool> komisyonTutar)
    {
        var sonuc = satirlar.ToArray();
        foreach (var s in oneri.Satirlar)
        {
            var cikar = s.Durum == YuzdeElliDurumu.MuafDegilOnerilir
                        || (s.Durum == YuzdeElliDurumu.KomisyonBelirler && !komisyonTutar(s.SatirNo));
            if (cikar) sonuc[s.SatirNo] = sonuc[s.SatirNo] with { Karar = MuafiyetKarari.MuafDegil };
        }
        return sonuc;
    }

    private static bool YuzdeElliEngeliVar(TamamlamaSonucu sonuc) => sonuc.Engeller.Any(e => e.Contains("%50'sini"));

    [Theory]
    [InlineData("10", false)]  // toplam 30: tam sınır
    [InlineData("9.5", false)] // 0,5 eksik
    [InlineData("10.5", true)] // 0,5 fazla
    public void OneriYalnizcaSinirAsilincaUretilir(string ccAkts, bool beklenir)
    {
        var oneri = Oneri(30, Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BB, 10),
            Ns(3, HarfNotu.CC, decimal.Parse(ccAkts, System.Globalization.CultureInfo.InvariantCulture)));

        Assert.Equal(beklenir, oneri is not null);
        if (!beklenir) return;
        Assert.Equal(30m, oneri!.Sinir);
        Assert.Equal(30.5m, oneri.MuafAkts);
        Assert.Equal([Kal, Kal, Cik], Durumlar(oneri));
    }

    [Fact]
    public void NotlarAAdanCCyeSiralanir() // girdi sırası önemsiz
    {
        var oneri = Oneri(18,
            Ns(1, HarfNotu.CC, 6), Ns(2, HarfNotu.AA, 6), Ns(3, HarfNotu.CB, 6), Ns(4, HarfNotu.BA, 6), Ns(5, HarfNotu.BB, 6));
        Assert.Equal([Cik, Kal, Cik, Kal, Kal], Durumlar(oneri)); // AA + BA + BB = 18
    }

    [Fact]
    public void IlkSigmayanDersteDurulur() // K2-b: BB sığmayınca, sığacak olsa da daha düşük notlu CC alınmaz
    {
        var oneri = Oneri(30, Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BA, 10), Ns(3, HarfNotu.BB, 12), Ns(4, HarfNotu.CC, 4));
        Assert.Equal([Kal, Kal, Cik, Cik], Durumlar(oneri));
        Assert.Null(oneri!.EsitNotKapasitesi); // kesim grubu tek satırlı
    }

    [Fact]
    public void EsitNotluDerslerSigarsaKalir() // eşitlik yalnızca kesim grubunda önemlidir
    {
        var oneri = Oneri(20, Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BB, 4), Ns(3, HarfNotu.BB, 4), Ns(4, HarfNotu.CC, 6));
        Assert.Equal([Kal, Kal, Kal, Cik], Durumlar(oneri));
        Assert.Null(oneri!.EsitNotKapasitesi);
    }

    [Fact]
    public void KesimGrubundakiEsitNotlularKomisyonaBirakilir() // A5: sistem eşitler arasında seçmez
    {
        var oneri = Oneri(20, Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BB, 6), Ns(3, HarfNotu.BB, 6), Ns(4, HarfNotu.CC, 2));
        Assert.Equal([Kal, Esit, Esit, Cik], Durumlar(oneri));
        Assert.Equal(10m, oneri!.EsitNotKapasitesi); // bu gruptan en fazla 10 AKTS kalabilir
    }

    [Fact]
    public void EsitNotKapasitesiHicbirineYetmezseHepsiCikar()
    {
        var oneri = Oneri(20, Ns(1, HarfNotu.AA, 16), Ns(2, HarfNotu.BB, 6), Ns(3, HarfNotu.BB, 6));
        Assert.Equal([Kal, Cik, Cik], Durumlar(oneri)); // kalan 4 AKTS, iki dersin de 6'sından az
        Assert.Null(oneri!.EsitNotKapasitesi);
    }

    [Fact]
    public void MSatirlariAltVeUstSinirlaDegerlendirilir()
    {
        // m = 5. AA (10) ve BA'lar (24): M'lerin hepsi önde olsa da sığar → Kalır. BB (30): M'siz sığar, M'lerle sığmaz →
        // M'nin yerine bağlı. CC (34): M'siz de sığmaz → Muaf değil önerilir. M satırı: komisyon belirler.
        var oneri = Oneri(30, Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BA, 8), Ns(3, HarfNotu.BA, 6), Ns(4, HarfNotu.BB, 6),
            Ns(5, HarfNotu.CC, 4), Ns(6, HarfNotu.NotsuzBasarili, 5));
        Assert.Equal([Kal, Kal, Kal, MBagli, Cik, Mn], Durumlar(oneri));
    }

    [Fact]
    public void HarfliDerslerSigsaBileMSatirlarinaBagliKalabilir()
    {
        var oneri = Oneri(30, Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BB, 10), Ns(3, HarfNotu.NotsuzBasarili, 12));
        Assert.Equal([Kal, MBagli, Mn], Durumlar(oneri)); // harfliler 20 ≤ 30; M'lerle 32 > 30
    }

    [Fact]
    public void MSatirlariEnBasaVeyaEnSonaYerlestirilmez() // K1-c
    {
        // M en başta sayılsaydı AA çıkardı, en sonda sayılsaydı AA kalırdı; sistem ikisini de varsaymaz.
        var oneri = Oneri(10, Ns(1, HarfNotu.NotsuzBasarili, 6), Ns(2, HarfNotu.AA, 6));
        Assert.Equal([Mn, MBagli], Durumlar(oneri));
    }

    [Fact]
    public void BirIkiSatiriBolunmez() // iki hedefin AKTS'si tek parça; kaynağın notuyla sıralanır
    {
        var oneri = Oneri(15, Ns(1, HarfNotu.AA, 6), S([K(2, HarfNotu.BA)], [H(2, 6), H(3, 6)], MuafiyetKarari.BA),
            Ns(4, HarfNotu.CC, 3));
        Assert.Equal(21m, oneri!.MuafAkts);
        Assert.Equal([Kal, Cik, Cik], Durumlar(oneri)); // 6 + 12 = 18 > 15: 1:2 çıkar, CC de alınmaz (K2-b)
    }

    [Fact]
    public void SiralamaKaynakNotuylaYapilir_KararNotuylaDegil()
    {
        // 1:1: kaynak BA, karar (yanlışlıkla) CC → BA olarak sıralanır.
        Assert.Equal([Kal, Cik], Durumlar(Oneri(6, S([K(1, HarfNotu.BA)], [H(1, 6)], MuafiyetKarari.CC), Ns(2, HarfNotu.BB, 6))));
        // N:1: kaynaklar CC ve AA → en yüksek kaynak notu AA; karar CC olsa da BA'nın önüne geçer.
        Assert.Equal([Cik, Kal], Durumlar(Oneri(8, Ns(1, HarfNotu.BA, 8),
            S([K(2, HarfNotu.CC, 4), K(3, HarfNotu.AA, 4)], [H(4, 8)], MuafiyetKarari.CC))));
    }

    [Fact]
    public void CokBirdeNotsuzVeHarfliKarisiksaHarfNotlularinEnYuksegiKullanilir() // NotOnerisi ile aynı
    {
        var oneri = Oneri(6, Ns(1, HarfNotu.BB, 6),
            S([K(2, HarfNotu.NotsuzBasarili, 3), K(3, HarfNotu.CB, 3)], [H(4, 6)], MuafiyetKarari.CB));
        Assert.Equal([Kal, Cik], Durumlar(oneri)); // CB olarak sıralanır, M kümesine girmez
    }

    [Fact]
    public void CokBirdeKaynaklarinHepsiNotsuzBasariliysaMKumesindedir()
    {
        var oneri = Oneri(6, Ns(1, HarfNotu.BB, 6),
            S([K(2, HarfNotu.NotsuzBasarili, 3), K(3, HarfNotu.NotsuzBasarili, 3)], [H(4, 6)], MuafiyetKarari.M));
        Assert.Equal([MBagli, Mn], Durumlar(oneri));
    }

    [Fact]
    public void MuafDegilKararsizVeKarsiligiOlmayanSatirlarOneriyeGirmez() // MuafAkts ile aynı satır kümesi
    {
        var oneri = Oneri(10,
            Ns(1, HarfNotu.AA, 8),
            S([K(2, HarfNotu.AA)], [H(2, 8)], MuafiyetKarari.MuafDegil),
            S([K(3, HarfNotu.AA)], [H(3, 8)]),
            S([K(4, HarfNotu.AA)], [], MuafiyetKarari.MuafDegil),
            Ns(5, HarfNotu.BB, 4));
        Assert.Equal(12m, oneri!.MuafAkts);
        Assert.Equal([0, 4], oneri.Satirlar.Select(s => s.SatirNo).Order());
        Assert.Equal([Kal, Cik], Durumlar(oneri));
    }

    [Fact]
    public void OrtakZorunluHedefliSatirDaSiralanir() // SÜ-Y Md. 7/1 %50 hesabının dışında tutmaz
    {
        var oneri = Oneri(6, Ns(1, HarfNotu.BB, 6), S([K(2, HarfNotu.AA)], [Oz(2, 6)], MuafiyetKarari.AA));
        Assert.Equal([Cik, Kal], Durumlar(oneri));
    }

    [Fact]
    public void AfIleGelendeOneriUretilmez()
    {
        var g = Girdi([MuafSatir(1, 100), MuafSatir(2, 100)], kayit: GirisTuru.Af);
        Assert.Null(IntibakKurallari.YuzdeElliOnerisiUret(g));
    }

    [Fact]
    public void KayitSekliBilinmiyorsaOneriUretilmez() // af istisnası tahmin edilmez; Tamamla zaten engel verir
    {
        var g = Girdi([MuafSatir(1, 100), MuafSatir(2, 100)], kayit: null);
        Assert.Null(IntibakKurallari.YuzdeElliOnerisiUret(g));
    }

    // ---- Öneri ile %50 engelinin tutarlılığı ----

    [Theory]
    [InlineData(60, GirisTuru.Yks)]   // sınır 30, muaf 30,5: aşılıyor
    [InlineData(61, GirisTuru.Yks)]   // sınır 30,5: tam
    [InlineData(62, GirisTuru.Yks)]   // sınır 31: altında
    [InlineData(60, GirisTuru.Af)]    // af: sınır yok
    [InlineData(60, null)]            // kayıt şekli bilinmiyor
    public void OneriVarligiYuzdeElliEngeliyleAynidir(int programAkts, GirisTuru? kayit)
    {
        var g = Girdi([Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BB, 10), Ns(3, HarfNotu.CC, 10.5m)], kayit: kayit,
            programAkts: programAkts);
        Assert.Equal(YuzdeElliEngeliVar(IntibakKurallari.Tamamla(g)), IntibakKurallari.YuzdeElliOnerisiUret(g) is not null);
    }

    public static TheoryData<decimal, DegerlendirmeSatiri[]> AsimSenaryolari => new()
    {
        { 18, [Ns(1, HarfNotu.CC, 6), Ns(2, HarfNotu.AA, 6), Ns(3, HarfNotu.CB, 6), Ns(4, HarfNotu.BA, 6), Ns(5, HarfNotu.BB, 6)] },
        { 30, [Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BA, 10), Ns(3, HarfNotu.BB, 12), Ns(4, HarfNotu.CC, 4)] },
        { 20, [Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BB, 6), Ns(3, HarfNotu.BB, 6), Ns(4, HarfNotu.CC, 2)] },
        { 30, [Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BA, 8), Ns(3, HarfNotu.BA, 6), Ns(4, HarfNotu.BB, 6), Ns(5, HarfNotu.CC, 4), Ns(6, HarfNotu.NotsuzBasarili, 5)] },
        { 15, [Ns(1, HarfNotu.AA, 6), S([K(2, HarfNotu.BA)], [H(2, 6), H(3, 6)], MuafiyetKarari.BA), Ns(4, HarfNotu.CC, 3)] },
    };

    [Theory]
    [MemberData(nameof(AsimSenaryolari))]
    public void KalanSatirlarSiniriAsmaz(decimal sinir, DegerlendirmeSatiri[] satirlar)
    {
        var oneri = Oneri(sinir, satirlar)!;
        var kalan = oneri.Satirlar.Where(s => s.Durum == YuzdeElliDurumu.Kalir).Sum(s => satirlar[s.SatirNo].Hedefler.Sum(h => h.Akts));
        Assert.True(kalan <= oneri.Sinir);
    }

    [Theory]
    [MemberData(nameof(AsimSenaryolari))]
    public void OneriTamamlaEngeliniKaldirmaz_UygulanincaEngelKalkar(decimal sinir, DegerlendirmeSatiri[] satirlar)
    {
        var oneri = Oneri(sinir, satirlar)!;
        Assert.True(YuzdeElliEngeliVar(IntibakKurallari.Tamamla(Girdi(satirlar, programAkts: sinir * 2)))); // öneri engeli kaldırmaz

        // Komisyon "Komisyon belirler" satırlarının hepsini çıkarsa da engel kalkar (en temkinli çözüm).
        var uygulanmis = Uygula(satirlar, oneri, _ => false);
        Assert.False(YuzdeElliEngeliVar(IntibakKurallari.Tamamla(Girdi(uygulanmis, programAkts: sinir * 2))));
    }

    [Fact]
    public void KomisyonunKurallaUyumluSecimleriEngeliKaldirir()
    {
        DegerlendirmeSatiri[] satirlar = [Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BA, 8), Ns(3, HarfNotu.BA, 6),
            Ns(4, HarfNotu.BB, 6), Ns(5, HarfNotu.CC, 4), Ns(6, HarfNotu.NotsuzBasarili, 5)];
        var oneri = Oneri(30, satirlar)!;

        // M, BB'nin önünde: M kalır, BB çıkar → 29.
        var mOnde = Uygula(satirlar, oneri, no => no == 5);
        Assert.Equal(29m, IntibakKurallari.MuafAkts(mOnde));
        Assert.False(YuzdeElliEngeliVar(IntibakKurallari.Tamamla(Girdi(mOnde, programAkts: 60))));

        // M, BB'nin arkasında: BB kalır, M çıkar → 30 (tam sınır).
        var mArkada = Uygula(satirlar, oneri, no => no == 3);
        Assert.Equal(30m, IntibakKurallari.MuafAkts(mArkada));
        Assert.False(YuzdeElliEngeliVar(IntibakKurallari.Tamamla(Girdi(mArkada, programAkts: 60))));

        // Eşit notlu kesim grubundan biri kalır: 10 + 6 = 16 ≤ 20.
        DegerlendirmeSatiri[] esitler = [Ns(1, HarfNotu.AA, 10), Ns(2, HarfNotu.BB, 6), Ns(3, HarfNotu.BB, 6), Ns(4, HarfNotu.CC, 2)];
        var birBbKalir = Uygula(esitler, Oneri(20, esitler)!, no => no == 1);
        Assert.False(YuzdeElliEngeliVar(IntibakKurallari.Tamamla(Girdi(birBbKalir, programAkts: 40))));
    }

    // 120 AKTS üzeri: sistem sınıf atamaz; komisyon 1–4 arasında elle belirler ve bu sonuçta işaretlenir.

    [Fact]
    public void YuzYirmiUzerindeSinifGirilmedenTamamlanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 121)], kayit: GirisTuru.Af, yariyil: 7));

        Assert.False(sonuc.Tamamlanabilir);
        Assert.Contains("Muaf AKTS 120'yi aştığı için intibak sınıfını komisyon belirlemeli (1–4).", sonuc.Engeller);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 5)]
    [InlineData(4, 7)]
    public void YuzYirmiUzerindeKomisyonunSinifiElleGirilmisOlarakSaklanir(byte sinif, byte yariyil)
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 121)], kayit: GirisTuru.Af, elleSinif: sinif, yariyil: yariyil));

        Assert.True(sonuc.Tamamlanabilir);
        Assert.Equal(new IntibakSonucu(121m, sinif, true, yariyil, null), sonuc.Sonuc);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void ElleSinifBirIleDortArasindaOlmali(byte sinif)
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 130)], kayit: GirisTuru.Af, elleSinif: sinif));
        Assert.Contains("Sınıf 1 ile 4 arasında olmalı.", sonuc.Engeller);
    }

    [Fact]
    public void YuzYirmiyeKadarElleSinifGirilmez()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 50)], elleSinif: 4, yariyil: 3));
        Assert.Contains("Muaf AKTS 120'yi aşmadığı için sınıf hesaplanır (2. sınıf); elle sınıf girilmez.", sonuc.Engeller);
    }

    // Yarıyıl: sistem seçmez; komisyonun seçimi sınıfa ait olmalı.

    [Fact]
    public void YariyilSecilmedenTamamlanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 50)], yariyil: null));
        Assert.Contains("İntibak yarıyılı seçilmemiş (2. sınıf: 3 veya 4. yarıyıl).", sonuc.Engeller);
    }

    [Fact]
    public void SecilenYariyilSinifaAitOlmali()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 50)], yariyil: 5));
        Assert.Contains("5. yarıyıl 2. sınıfa ait değil (3 veya 4. yarıyıl).", sonuc.Engeller);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void SinifinIkiYariyilindanHerbiriSecilebilir(byte yariyil)
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 41)], yariyil: yariyil));
        Assert.Equal(yariyil, sonuc.Sonuc!.Yariyil);
    }

    // Durum: karar yalnızca "İnceleniyor"da tamamlanır.

    [Theory]
    [InlineData(BasvuruDurumu.Taslak)]
    [InlineData(BasvuruDurumu.Yeni)]
    [InlineData(BasvuruDurumu.KararHazir)]
    [InlineData(BasvuruDurumu.UstYaziHazir)]
    [InlineData(BasvuruDurumu.DekanligaGonderildi)]
    public void InceleniyorDisindaTamamlanmaz(BasvuruDurumu durum)
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([MuafSatir(1, 6)], durum: durum));
        Assert.Contains("Karar yalnızca “İnceleniyor” durumundaki başvuruda tamamlanır.", sonuc.Engeller);
    }

    [Fact]
    public void ButunEngellerBirlikteListelenir()
    {
        var talep = new[] { K(1), K(2), K(3) };
        var satirlar = new[] { S([K(1)], [H(1)]), S([K(2)], [], MuafiyetKarari.CC) };

        var sonuc = IntibakKurallari.Tamamla(Girdi(satirlar, kayit: null, yariyil: null, durum: BasvuruDurumu.Yeni, talep: talep));

        Assert.Equal(6, sonuc.Engeller.Count);
    }

    // ---- Durum geçişleri ----

    [Fact]
    public void IlkIslemleYeniBasvuruInceleniyorOlur()
    {
        Assert.Equal(BasvuruDurumu.Inceleniyor, IntibakKurallari.IslemSonrasiDurum(BasvuruDurumu.Yeni));
        Assert.Equal(BasvuruDurumu.Inceleniyor, IntibakKurallari.IslemSonrasiDurum(BasvuruDurumu.Inceleniyor));
    }

    [Theory]
    [InlineData(BasvuruDurumu.Taslak)]
    [InlineData(BasvuruDurumu.KararHazir)]
    [InlineData(BasvuruDurumu.UstYaziHazir)]
    [InlineData(BasvuruDurumu.DekanligaGonderildi)]
    public void TaslakVeKararSonrasiBasvurudaDegerlendirmeIslemiYapilmaz(BasvuruDurumu durum)
    {
        Assert.False(IntibakKurallari.DegerlendirilebilirMi(durum));
        Assert.Throws<InvalidOperationException>(() => IntibakKurallari.IslemSonrasiDurum(durum));
    }

    [Fact]
    public void YalnizcaKararHazirBasvuruYenidenAcilir()
    {
        Assert.All(Enum.GetValues<BasvuruDurumu>(), d =>
            Assert.Equal(d == BasvuruDurumu.KararHazir, IntibakKurallari.YenidenAcilabilirMi(d)));
    }

    [Fact]
    public void YalnizcaInceleniyorBasvuruTamamlanabilir()
    {
        Assert.All(Enum.GetValues<BasvuruDurumu>(), d =>
            Assert.Equal(d == BasvuruDurumu.Inceleniyor, IntibakKurallari.TamamlanabilirMi(d)));
    }

    // ---- CC koşulu (SÜ-Y Md. 8/1) ----

    [Theory]
    [InlineData(HarfNotu.AA, true)]
    [InlineData(HarfNotu.CB, true)]
    [InlineData(HarfNotu.CC, true)]
    [InlineData(HarfNotu.NotsuzBasarili, true)] // Md. 8/8: notu yok ama başarılı
    [InlineData(HarfNotu.DC, false)]
    [InlineData(HarfNotu.FF, false)]
    [InlineData(HarfNotu.F, false)]
    public void CcKosuluBireBirdeKaynakNotunaGoreBelirlenir(HarfNotu not, bool saglanir) =>
        Assert.Equal(saglanir, IntibakKurallari.CcKosuluSaglaniyorMu(S([K(1, not)], [H(1)])));

    [Fact]
    public void CcKosuluCokBirdeHerKaynakIcinAranir()
    {
        Assert.True(IntibakKurallari.CcKosuluSaglaniyorMu(S([K(1, HarfNotu.AA, 3), K(2, HarfNotu.CC, 3)], [H(1)])));
        Assert.True(IntibakKurallari.CcKosuluSaglaniyorMu(S([K(1, HarfNotu.NotsuzBasarili, 3), K(2, HarfNotu.CC, 3)], [H(1)])));
        Assert.False(IntibakKurallari.CcKosuluSaglaniyorMu(S([K(1, HarfNotu.AA, 3), K(2, HarfNotu.DC, 3)], [H(1)])));
    }

    [Theory]
    [InlineData(HarfNotu.DC)]
    [InlineData(HarfNotu.FF)]
    [InlineData(HarfNotu.F)]
    public void CcAltindaBireBirdeMuafKarariTamamlanmaz(HarfNotu not)
    {
        foreach (var karar in Enum.GetValues<MuafiyetKarari>().Where(k => k != MuafiyetKarari.MuafDegil))
        {
            var sonuc = IntibakKurallari.Tamamla(Girdi([S([K(1, not)], [H(1)], karar)]));
            Assert.False(sonuc.Tamamlanabilir);
            Assert.Contains($"KYN1 → BLM1: KYN1 ({not}) CC altında; yalnızca “Muaf değil” kararı verilebilir (SÜ-Y Md. 8/1).", sonuc.Engeller);
        }
    }

    [Fact]
    public void OrtakZorunluHedefteDeCcAltindaMuafKarariTamamlanmaz() // SÜ-Y Md. 7/1 CC şartını kaldırmaz
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([S([K(1, HarfNotu.DC)], [Oz(1)], MuafiyetKarari.BB)]));
        Assert.False(sonuc.Tamamlanabilir);
        Assert.Contains("KYN1 → BLM1: KYN1 (DC) CC altında; yalnızca “Muaf değil” kararı verilebilir (SÜ-Y Md. 8/1).", sonuc.Engeller);
    }

    [Fact]
    public void CcAltindaMuafDegilKarariylaTamamlanir()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([S([K(1, HarfNotu.DC)], [H(1)], MuafiyetKarari.MuafDegil), MuafSatir(2, 6)]));
        Assert.True(sonuc.Tamamlanabilir);
        Assert.Equal(6, sonuc.Sonuc!.MuafAkts); // "Muaf değil" satırı muaf AKTS'ye katılmaz
    }

    [Fact]
    public void CokBirdeTekKaynakCcAltindaysaMuafKarariTamamlanmaz()
    {
        var sonuc = IntibakKurallari.Tamamla(Girdi([S([K(1, HarfNotu.AA, 3), K(2, HarfNotu.DC, 3)], [H(1)], MuafiyetKarari.AA)]));
        Assert.Equal(["KYN1 + KYN2 → BLM1: KYN2 (DC) CC altında; yalnızca “Muaf değil” kararı verilebilir (SÜ-Y Md. 8/1)."], sonuc.Engeller);

        Assert.True(IntibakKurallari.Tamamla(Girdi([S([K(1, HarfNotu.AA, 3), K(2, HarfNotu.DC, 3)], [H(1)], MuafiyetKarari.MuafDegil)])).Tamamlanabilir);
        Assert.True(IntibakKurallari.Tamamla(Girdi([S([K(1, HarfNotu.AA, 3), K(2, HarfNotu.CC, 3)], [H(1)], MuafiyetKarari.AA)])).Tamamlanabilir);
    }

    [Fact]
    public void CcVeNotsuzBasariliKaynakTamamlanir()
    {
        Assert.True(IntibakKurallari.Tamamla(Girdi([S([K(1, HarfNotu.CC)], [H(1)], MuafiyetKarari.CC)])).Tamamlanabilir);
        Assert.True(IntibakKurallari.Tamamla(Girdi([S([K(1, HarfNotu.NotsuzBasarili)], [H(1)], MuafiyetKarari.M)])).Tamamlanabilir);
    }

    [Theory]
    [InlineData(HarfNotu.DC)]
    [InlineData(HarfNotu.FF)]
    [InlineData(HarfNotu.F)]
    public void CcAltindaNotOnerisiYapilmaz(HarfNotu not)
    {
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, not)], [H(1)])));
        Assert.Null(IntibakKurallari.NotOnerisi(S([K(1, HarfNotu.AA, 3), K(2, not, 3)], [H(1)])));
    }
}
