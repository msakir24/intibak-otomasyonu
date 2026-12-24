using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;

namespace Intibak.Tests.Komisyon;

// Saklanan eşleştirmelerden kural girdilerine çeviri ve komisyon işleminin ön koşulları; veritabanı kullanılmaz, veriler sentetiktir.
public class DegerlendirmeVerisiTestleri
{
    private static TranskriptDersi Td(int id, HarfNotu not = HarfNotu.BB, decimal? akts = 5, bool secili = false, byte? saat = null) =>
        new() { Id = id, BasvuruId = 1, Kod = $"K{id}", Ad = $"Ders {id}", HarfNotu = not, Akts = akts, HaftalikSaat = saat, Sira = id, MuafiyetIsteniyor = secili };

    private static Ders Bd(int id, decimal akts = 4, DersTuru tur = DersTuru.Zorunlu, byte? teorik = 3, byte? uygulama = 0) =>
        new() { Id = id, MufredatId = 7, Kod = $"B{id}", Ad = $"Bölüm {id}", Akts = akts, Tur = tur, TeorikSaat = teorik, UygulamaSaat = uygulama };

    private static Eslestirme Es(int id, int sira, TranskriptDersi[] kaynaklar, Ders[] hedefler, MuafiyetKarari? karar = null) => new()
    {
        Id = id, BasvuruId = 1, Sira = sira, Karar = karar,
        Kaynaklar = kaynaklar.Select(k => new EslestirmeKaynagi { EslestirmeId = id, BasvuruId = 1, TranskriptDersiId = k.Id, TranskriptDersi = k }).ToList(),
        Hedefler = hedefler.Select(h => new EslestirmeHedefi { EslestirmeId = id, BasvuruId = 1, MufredatId = 7, DersId = h.Id, Ders = h }).ToList(),
    };

    [Fact]
    public void EslestirmelerSiraylaKuralSatirlarinaCevrilir()
    {
        var (k1, k2, k3) = (Td(1, HarfNotu.AA), Td(2, HarfNotu.CB, akts: null), Td(3));
        var satirlar = DegerlendirmeVerisi.Satirlar([
            Es(10, 2, [k3, k2], [Bd(101)], MuafiyetKarari.BB),
            Es(11, 1, [k1], [Bd(103), Bd(102)]),
        ]);

        Assert.Equal(2, satirlar.Count);
        Assert.Equal([1], satirlar[0].Kaynaklar.Select(k => k.TranskriptDersiId));
        Assert.Equal([102, 103], satirlar[0].Hedefler.Select(h => h.DersId));
        Assert.Null(satirlar[0].Karar);
        Assert.Equal(EslestirmeBicimi.BirIki, IntibakKurallari.Bicim(satirlar[0]));

        Assert.Equal([HarfNotu.AA], satirlar[0].Kaynaklar.Select(k => k.HarfNotu)); // 1:2: tek kaynağın notu (R5 sıralaması)

        Assert.Equal([2, 3], satirlar[1].Kaynaklar.Select(k => k.TranskriptDersiId)); // transkript sırasıyla
        Assert.Equal([HarfNotu.CB, HarfNotu.BB], satirlar[1].Kaynaklar.Select(k => k.HarfNotu)); // N:1: her kaynağın kendi notu
        Assert.Null(satirlar[1].Kaynaklar[0].Akts);
        Assert.Equal(MuafiyetKarari.BB, satirlar[1].Karar);
        Assert.Equal(EslestirmeBicimi.CokBir, IntibakKurallari.Bicim(satirlar[1]));
    }

    [Theory]
    [InlineData(DersTuru.Zorunlu)]
    [InlineData(DersTuru.OrtakZorunlu)]
    [InlineData(DersTuru.Secmeli)]
    public void HedefDersinTuruBolumDersindenAlinir(DersTuru tur) // R4: ortak zorunlu istisnası türe bağlıdır
    {
        var hedef = DegerlendirmeVerisi.Hedef(Bd(101, akts: 3, tur: tur));
        Assert.Equal(new HedefDers(101, "B101", 3, tur, 3), hedef);
    }

    // ---- R8: haftalık saat ----

    [Theory]
    [InlineData((byte)3, (byte)0, 3)]
    [InlineData((byte)2, (byte)2, 4)]
    [InlineData((byte)0, (byte)2, 2)]
    public void HedefSaatiTeorikVeUygulamaToplamidir(byte teorik, byte uygulama, int beklenen)
    {
        Assert.Equal(beklenen, DegerlendirmeVerisi.Hedef(Bd(101, teorik: teorik, uygulama: uygulama)).HaftalikSaat);
    }

    [Fact]
    public void HedefinTeorikVeyaUygulamaSaatiEksikseSaatBosKalir() // tahmin edilmez; kural uyarı üretir
    {
        Assert.Null(DegerlendirmeVerisi.Hedef(Bd(101, teorik: null, uygulama: 2)).HaftalikSaat);
        Assert.Null(DegerlendirmeVerisi.Hedef(Bd(101, teorik: 3, uygulama: null)).HaftalikSaat);
        Assert.Null(DegerlendirmeVerisi.Hedef(Bd(101, teorik: null, uygulama: null)).HaftalikSaat);
    }

    [Fact]
    public void KaynakDersHaftalikSaatiTasir()
    {
        Assert.Equal((byte?)5, DegerlendirmeVerisi.Kaynak(Td(1, akts: null, saat: 5)).HaftalikSaat);
        Assert.Null(DegerlendirmeVerisi.Kaynak(Td(1)).HaftalikSaat);

        var satir = DegerlendirmeVerisi.Satir(Es(1, 1, [Td(1, akts: null, saat: 2), Td(2, akts: null, saat: 3)], [Bd(101, teorik: 3, uygulama: 2)]));
        Assert.Equal([(byte?)2, (byte?)3], satir.Kaynaklar.Select(k => k.HaftalikSaat));
        Assert.Equal(5, satir.Hedefler[0].HaftalikSaat);
        Assert.Empty(IntibakKurallari.Uyarilar(satir)); // 2 + 3 = 5 ≥ 5
    }

    [Fact]
    public void KarsiligiOlmayanDersBirSifirSatiridir()
    {
        var satir = DegerlendirmeVerisi.Satir(Es(1, 1, [Td(1)], [], MuafiyetKarari.MuafDegil));
        Assert.Equal(EslestirmeBicimi.BirSifir, IntibakKurallari.Bicim(satir));
        Assert.Empty(satir.Hedefler);
    }

    [Fact]
    public void TalepEdilenDerslerGonderimKuraliylaAynidir()
    {
        TranskriptDersi[] dersler = [Td(1, secili: true), Td(2), Td(3, HarfNotu.FF, secili: true)];

        Assert.Equal([1, 2], DegerlendirmeVerisi.TalepEdilenDersler(MuafiyetTalebiTuru.TumUygunDersler, dersler).Select(d => d.Id));
        Assert.Equal([1], DegerlendirmeVerisi.TalepEdilenDersler(MuafiyetTalebiTuru.SecilenDersler, dersler).Select(d => d.Id));
        Assert.Empty(DegerlendirmeVerisi.TalepEdilenDersler(null, dersler));
    }

    [Fact]
    public void BaglamDegistirilenEslestirmeninDersleriniDisaridaBirakir()
    {
        var (k1, k2) = (Td(1), Td(2));
        var basvuru = new MuafiyetBasvurusu
        {
            Id = 1, BasvuruNo = "M-2026-00001", OgrenciKullaniciId = "o1", TalepTuru = MuafiyetTalebiTuru.TumUygunDersler,
            TranskriptDersleri = [k1, k2, Td(3, HarfNotu.F)],
            Eslestirmeler = [Es(10, 1, [k1], [Bd(101)]), Es(11, 2, [k2], [Bd(102)])],
        };
        var mufredat = new Dictionary<int, string> { [101] = "B101", [102] = "B102" };

        var baglam = DegerlendirmeVerisi.Baglam(basvuru, mufredat, haricEslestirmeId: 10);

        Assert.Equal([1, 2], baglam.TalepEdilenIdler.Order());
        Assert.Equal([2], baglam.DigerKaynaklar);
        Assert.Equal([102], baglam.DigerHedefler);
        Assert.Equal(3, baglam.TranskriptKodlari.Count);
        Assert.Empty(EslestirmeDogrulamasi.Hatalar(new EslestirmeTalebi(10, [1], [101], null), baglam));
        Assert.NotEmpty(EslestirmeDogrulamasi.Hatalar(new EslestirmeTalebi(10, [1], [102], null), baglam));
    }

    // ---- Komisyon işleminin ön koşulları ----

    [Fact]
    public void TaslakPersoneleBulunamadiOlarakDoner() =>
        Assert.Equal([KomisyonIslemKurallari.Bulunamadi],
            KomisyonIslemKurallari.Engeller(BasvuruDurumu.Taslak, 7, IntibakKurallari.DegerlendirilebilirMi));

    [Theory]
    [InlineData(BasvuruDurumu.Yeni)]
    [InlineData(BasvuruDurumu.Inceleniyor)]
    public void DegerlendirilebilirDurumdaMufredatliBasvurudaEngelYok(BasvuruDurumu durum) =>
        Assert.Empty(KomisyonIslemKurallari.Engeller(durum, 7, IntibakKurallari.DegerlendirilebilirMi));

    [Theory]
    [InlineData(BasvuruDurumu.KararHazir, "Karar hazır")]
    [InlineData(BasvuruDurumu.UstYaziHazir, "Üst yazı hazır")]
    [InlineData(BasvuruDurumu.DekanligaGonderildi, "Dekanlığa gönderildi")]
    public void UygunOlmayanDurumdaIslemYapilmaz(BasvuruDurumu durum, string ad) =>
        Assert.Equal([$"“{ad}” durumundaki başvuruda bu işlem yapılmaz."],
            KomisyonIslemKurallari.Engeller(durum, 7, IntibakKurallari.DegerlendirilebilirMi));

    [Fact]
    public void MufredatsizBasvurudaIslemYapilmaz()
    {
        Assert.Equal([KomisyonIslemKurallari.MufredatYok],
            KomisyonIslemKurallari.Engeller(BasvuruDurumu.Yeni, null, IntibakKurallari.DegerlendirilebilirMi));
        Assert.Equal(2, KomisyonIslemKurallari.Engeller(BasvuruDurumu.KararHazir, null, IntibakKurallari.DegerlendirilebilirMi).Count);
    }

    [Fact]
    public void YenidenAcmaYalnizcaKararHazirdaYapilir()
    {
        Assert.Empty(KomisyonIslemKurallari.Engeller(BasvuruDurumu.KararHazir, 7, IntibakKurallari.YenidenAcilabilirMi));
        Assert.NotEmpty(KomisyonIslemKurallari.Engeller(BasvuruDurumu.Inceleniyor, 7, IntibakKurallari.YenidenAcilabilirMi));
    }

    [Theory]
    [InlineData(BasvuruDurumu.Yeni, BasvuruDurumu.Inceleniyor)]
    [InlineData(BasvuruDurumu.Inceleniyor, BasvuruDurumu.Inceleniyor)]
    [InlineData(BasvuruDurumu.KararHazir, BasvuruDurumu.KararHazir)]
    public void IlkIslemYeniBasvuruyuIncelemeyeAlir(BasvuruDurumu once, BasvuruDurumu sonra) =>
        Assert.Equal(sonra, KomisyonIslemKurallari.IlkIslemSonrasi(once));
}
