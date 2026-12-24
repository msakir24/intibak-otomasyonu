using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;
using static Intibak.Tests.YazOkulu.YazOkuluTestVerisi;

namespace Intibak.Tests.YazOkulu;

/// <summary>Komisyon görüşü (Md. 19), sonuç yayını (Md. 20; kabul testi 9) ve dönem kuralları.</summary>
public class YazOkuluGorusVeYayinTestleri
{
    private static readonly DateTime Simdi = new(2027, 6, 1, 9, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(YazOkuluGorusu.Uygun, null, true, 0)]
    [InlineData(YazOkuluGorusu.Uygun, null, false, 1)] // içerik eşdeğerliği işaretlenmemiş
    [InlineData(YazOkuluGorusu.UygunDegil, "Kredi düşük", false, 0)]
    [InlineData(YazOkuluGorusu.UygunDegil, " ", false, 1)]
    [InlineData(null, null, false, 0)] // ara kayıt
    [InlineData((YazOkuluGorusu)3, null, true, 1)]
    public void GorusGerekceVeIcerikIsaretiKurallari(YazOkuluGorusu? gorus, string? gerekce, bool icerik, int hataSayisi) =>
        Assert.Equal(hataSayisi, YazOkuluGorusKurallari.Hatalar("SNT001", new(1, gorus, gerekce, icerik), Ayar).Count);

    [Fact]
    public void GerekceUzunluguSinirlidirIcerikOnayiAyarlaKapanir()
    {
        Assert.Empty(YazOkuluGorusKurallari.Hatalar("SNT001", new(1, YazOkuluGorusu.UygunDegil, new string('a', 1000), false), Ayar));
        Assert.Single(YazOkuluGorusKurallari.Hatalar("SNT001", new(1, YazOkuluGorusu.UygunDegil, new string('a', 1001), false), Ayar));
        Assert.Empty(YazOkuluGorusKurallari.Hatalar("SNT001", new(1, YazOkuluGorusu.Uygun, null, false), Ayar with { IcerikOnayiZorunlu = false }));
    }

    [Fact]
    public void HataliGorusVarsaHicbirKartDegismez()
    {
        var b = Gonderilmis(Kart(1), Kart(2));
        var (hatalar, degisenler) = YazOkuluGorusKurallari.Uygula(b,
            [new(1, YazOkuluGorusu.Uygun, null, true), new(2, YazOkuluGorusu.UygunDegil, null, false)], "uye-1", Simdi, Ayar);
        Assert.Single(hatalar);
        Assert.Empty(degisenler);
        Assert.All(b.Kartlar, k => Assert.Null(k.Gorus));
    }

    [Fact]
    public void BaskaBasvurununKartiVeYinelenenKartReddedilir()
    {
        var b = Gonderilmis(Kart(1));
        Assert.Single(YazOkuluGorusKurallari.Uygula(b, [new(99, YazOkuluGorusu.Uygun, null, true)], "uye-1", Simdi, Ayar).Hatalar);
        Assert.Single(YazOkuluGorusKurallari.Uygula(b, [new(1, null, null, false), new(1, YazOkuluGorusu.Uygun, null, true)], "uye-1", Simdi, Ayar).Hatalar);
    }

    [Fact]
    public void AyniGorusYenidenKaydedilinceGirenDegismezGeriAlinincaBosalir()
    {
        var b = Gonderilmis(Kart(1));
        var kart = b.Kartlar.Single();
        KartGorusu gorus = new(1, YazOkuluGorusu.UygunDegil, " Kredi düşük ", false);
        Assert.Equal([1], YazOkuluGorusKurallari.Uygula(b, [gorus], "uye-1", Simdi, Ayar).Degisenler);
        Assert.Equal(("Kredi düşük", "uye-1", (DateTime?)Simdi), (kart.Gerekce, kart.GorusGirenKullaniciId, kart.GorusZamani));

        Assert.Empty(YazOkuluGorusKurallari.Uygula(b, [gorus], "uye-2", Simdi.AddHours(1), Ayar).Degisenler);
        Assert.Equal("uye-1", kart.GorusGirenKullaniciId);

        Assert.Equal([1], YazOkuluGorusKurallari.Uygula(b, [new(1, null, "kalmamalı", true)], "uye-2", Simdi, Ayar).Degisenler);
        Assert.Equal((null, null, null, false), (kart.Gorus, kart.Gerekce, kart.GorusGirenKullaniciId, kart.IcerikEsdegerligiDegerlendirildi));
    }

    [Fact]
    public void ButunKartlardaGorusOlmadanTamamlanamaz()
    {
        var b = Gonderilmis(Kart(1), Kart(2));
        b.Kartlar.First().Gorus = YazOkuluGorusu.Uygun;
        Assert.StartsWith("SNT002", Assert.Single(YazOkuluGorusKurallari.TamamlamaEngelleri(b)));
        b.Kartlar.Last().Gorus = YazOkuluGorusu.UygunDegil;
        Assert.Empty(YazOkuluGorusKurallari.TamamlamaEngelleri(b));
    }

    [Fact]
    public void TaslakTamamlanmisVeYayinlanmisBasvurudaGorusDegistirilemez()
    {
        Assert.Equal(YazOkuluGorusKurallari.Bulunamadi, YazOkuluGorusKurallari.DuzenlemeEngeli(Taslak(Kart())));

        var b = Gonderilmis(Kart());
        Assert.Null(YazOkuluGorusKurallari.DuzenlemeEngeli(b));
        Assert.NotNull(YazOkuluGorusKurallari.YenidenAcmaEngeli(b));

        b.Durum = YazOkuluBasvuruDurumu.GorusTamamlandi;
        Assert.Equal(YazOkuluGorusKurallari.TamamlanmisGorus, YazOkuluGorusKurallari.DuzenlemeEngeli(b));
        Assert.Null(YazOkuluGorusKurallari.YenidenAcmaEngeli(b));
        Assert.False(YazOkuluGorusKurallari.OgrenciyeGorunurMu(b));
        Assert.Equal("Gönderildi, değerlendiriliyor", YazOkuluGorusKurallari.OgrenciyeDurum(b));

        b.Donem.SonucYayinlanmaZamani = Simdi;
        Assert.Equal(YazOkuluGorusKurallari.Yayinlandi, YazOkuluGorusKurallari.DuzenlemeEngeli(b));
        Assert.Equal(YazOkuluGorusKurallari.Yayinlandi, YazOkuluGorusKurallari.YenidenAcmaEngeli(b));
        Assert.True(YazOkuluGorusKurallari.OgrenciyeGorunurMu(b));
    }

    [Fact]
    public void GerekceOnerisiIlkUyusmazliktirYoksaBostur()
    {
        var kart = Kart(kredi: 2m);
        kart.DersOgretimDiliId = 2;
        var b = Gonderilmis(kart, Kart(2, kredi: 15m));
        var kontroller = YazOkuluOnKontrolleri.Hesapla(b, new Dictionary<int, YazOkuluDurumu>(), Ayar);
        Assert.StartsWith("Karşı dersin yerel kredisi", YazOkuluGorusKurallari.GerekceOnerisi(kontroller, 1));
        Assert.StartsWith("Dönemlik sınır", YazOkuluGorusKurallari.GerekceOnerisi(kontroller, 2)); // kartta yoksa genel kontrol

        var sorunsuz = YazOkuluOnKontrolleri.Hesapla(Gonderilmis(Kart()), new Dictionary<int, YazOkuluDurumu>(), Ayar);
        Assert.Null(YazOkuluGorusKurallari.GerekceOnerisi(sorunsuz, 1)); // "kontrol edilemedi" ret gerekçesi önerilmez
    }

    // ---- Yayın ----

    [Fact]
    public void ButunGonderilmisBasvurularTamamlanmadanSonucYayinlanamaz()
    {
        var donem = new YazOkuluDonemi { Yil = 2027, Acik = false };
        const YazOkuluBasvuruDurumu taslak = YazOkuluBasvuruDurumu.Taslak, bekleyen = YazOkuluBasvuruDurumu.Gonderildi, tamam = YazOkuluBasvuruDurumu.GorusTamamlandi;

        Assert.StartsWith("1 başvurunun", Assert.Single(YazOkuluGorusKurallari.YayinEngelleri(donem, [tamam, tamam, bekleyen])));
        Assert.Empty(YazOkuluGorusKurallari.YayinEngelleri(donem, [tamam, tamam, tamam]));
        Assert.Empty(YazOkuluGorusKurallari.YayinEngelleri(donem, [tamam, taslak])); // taslak yayını engellemez
        Assert.Single(YazOkuluGorusKurallari.YayinEngelleri(donem, [taslak]));
        Assert.Single(YazOkuluGorusKurallari.YayinEngelleri(donem, []));

        donem.Acik = true;
        Assert.Single(YazOkuluGorusKurallari.YayinEngelleri(donem, [tamam]));
        donem.Acik = false;
        donem.SonucYayinlanmaZamani = Simdi;
        Assert.Single(YazOkuluGorusKurallari.YayinEngelleri(donem, [tamam]));
    }

    // ---- Dönem ve ders durumu ----

    [Fact]
    public void DonemAcmaKurallari()
    {
        var kapali = new YazOkuluDonemi { Yil = 2027 };
        Assert.Null(YazOkuluDonemServisi.AcmaEngeli(2027, 2026, null, null));
        Assert.Null(YazOkuluDonemServisi.AcmaEngeli(2027, 2027, kapali, null)); // yeniden açma
        Assert.NotNull(YazOkuluDonemServisi.AcmaEngeli(2025, 2026, null, null));
        Assert.NotNull(YazOkuluDonemServisi.AcmaEngeli(2028, 2026, null, null));
        Assert.Contains("2026", YazOkuluDonemServisi.AcmaEngeli(2027, 2026, kapali, new YazOkuluDonemi { Yil = 2026, Acik = true }));
        Assert.Equal("Bu dönem zaten açık.", YazOkuluDonemServisi.AcmaEngeli(2027, 2027, kapali, kapali));
        Assert.NotNull(YazOkuluDonemServisi.AcmaEngeli(2027, 2027, new YazOkuluDonemi { Yil = 2027, SonucYayinlanmaZamani = Simdi }, null));
    }

    [Theory]
    [InlineData(2026, false, true)]
    [InlineData(2027, false, true)]
    [InlineData(2025, false, false)]
    [InlineData(2028, false, false)]
    [InlineData(2026, true, false)]
    public void DersYazDurumuYayinlanmamisGuncelYildaDegisir(short yil, bool yayinlandi, bool degisebilir) =>
        Assert.Equal(degisebilir, DersYazOkuluDurumuServisi.DegisiklikEngeli(yil, 2026, yayinlandi) is null);
}
