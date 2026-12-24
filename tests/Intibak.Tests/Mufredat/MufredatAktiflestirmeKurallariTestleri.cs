using Intibak.Web.Services;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Tests.Mufredat;

public class MufredatAktiflestirmeKurallariTestleri
{
    private static MufredatDenetimRaporu Rapor(
        bool gecerli = false,
        int ders = 192,
        int tekrarlananKod = 0,
        int havuzsuzSecmeli = 0,
        int havuzdakiZorunlu = 0,
        int yariyilAraligiDisinda = 0) => new(
            7, "Bilgisayar Mühendisliği Uygulamaları (NO) 2026", gecerli,
            ders, 100, 12, 80, 10, 16, 70, 0,
            tekrarlananKod, havuzsuzSecmeli, havuzdakiZorunlu, yariyilAraligiDisinda, 0, []);

    [Fact]
    public void TutarlıVeDoluTaslakPozitifAktsIleEtkinlestirilebilir()
    {
        Assert.Empty(MufredatAktiflestirmeKurallari.Eksikler(7, 240, Rapor()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ProgramAktsPozitifOlmalidir(decimal programAkts)
    {
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(7, programAkts, Rapor()),
            e => e.Contains("AKTS"));
    }

    [Theory]
    [InlineData(240.001)]
    [InlineData(1000)]
    public void ProgramAktsSutunSinirlariniAsamaz(decimal programAkts)
    {
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(7, programAkts, Rapor()),
            e => e.Contains("ondalık basamağı"));
    }

    [Fact]
    public void KayitOlmadanEtkinlestirmeReddedilir()
    {
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(7, 240, null),
            e => e.Contains("bulunamadı"));
    }

    [Fact]
    public void BaskaMufredatinRaporuKabulEdilmez()
    {
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(8, 240, Rapor()),
            e => e.Contains("ait değil"));
    }

    [Fact]
    public void TutarsizMufredatEtkinlestirilmez()
    {
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(7, 240, Rapor(tekrarlananKod: 1)),
            e => e.Contains("bütünlüğü"));
    }

    [Fact]
    public void BosMufredatEtkinlestirilmez()
    {
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(7, 240, Rapor(ders: 0)),
            e => e.Contains("en az bir ders"));
    }

    [Fact]
    public void GecerliMufredatTekrarEtkinlestirilmez()
    {
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(7, 240, Rapor(gecerli: true)),
            e => e.Contains("zaten geçerli"));
    }

    [Fact]
    public void GecersizKimlikReddedilir()
    {
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(0, 240, null),
            e => e.Contains("kimliği"));
    }

    // ---- Rapor engelleri (program AKTS'den bağımsız; bölüm paneli ekranı bunu kullanır) ----

    [Fact]
    public void RaporEksikleriProgramAktsiDenetlemez()
    {
        Assert.Empty(MufredatAktiflestirmeKurallari.RaporEksikleri(7, Rapor()));
        Assert.Contains(MufredatAktiflestirmeKurallari.RaporEksikleri(7, Rapor(tekrarlananKod: 1)), e => e.Contains("bütünlüğü"));
        Assert.Contains(MufredatAktiflestirmeKurallari.RaporEksikleri(7, null), e => e.Contains("bulunamadı"));
    }

    [Fact]
    public void EksiklerSirasiSabittir_KimlikAktsRapor()
    {
        var eksikler = MufredatAktiflestirmeKurallari.Eksikler(0, 0, Rapor(gecerli: true));

        Assert.Collection(eksikler,
            e => Assert.Contains("kimliği", e),
            e => Assert.Contains("AKTS", e),
            e => Assert.Contains("ait değil", e),
            e => Assert.Contains("zaten geçerli", e));
    }

    [Fact]
    public void TutarsizlikAyrintilariYalnizcaSifirdanBuyukKalemleriYazar()
    {
        Assert.Empty(MufredatAktiflestirmeKurallari.TutarsizlikAyrintilari(Rapor()));

        var ayrintilar = MufredatAktiflestirmeKurallari.TutarsizlikAyrintilari(
            Rapor(tekrarlananKod: 2, havuzsuzSecmeli: 3, havuzdakiZorunlu: 4, yariyilAraligiDisinda: 5));

        Assert.Equal(4, ayrintilar.Count);
        Assert.Contains("Tekrarlanan ders kodu: 2", ayrintilar);
        Assert.Contains("Havuza bağlı olmayan seçmeli ders: 3", ayrintilar);
        Assert.Contains(ayrintilar, a => a.EndsWith(": 4") && a.Contains("havuza bağlanmış"));
        Assert.Contains("Yarıyıl aralığı dışında kalan ders: 5", ayrintilar);
    }

    // ---- Form değeri: kültürden bağımsız, katı ayrıştırma ----

    [Theory]
    [InlineData("240", 240)]
    [InlineData(" 240 ", 240)]
    [InlineData("240,5", 240.5)]
    [InlineData("240.5", 240.5)] // tr-TR model bağlayıcısı bunu 2405 okuyabilirdi
    [InlineData("0,25", 0.25)]
    [InlineData("240,125", 240.125)] // biçim geçerli; ondalık basamak sınırı Eksikler'de denetlenir
    public void AktsMetniKulturdenBagimsizAyristirilir(string metin, double beklenen)
    {
        Assert.True(MufredatAktiflestirmeKurallari.AktsAyristir(metin, out var akts));
        Assert.Equal((decimal)beklenen, akts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("1e2")]
    [InlineData("1.000,5")]
    [InlineData("2 40")]
    [InlineData(",5")]
    [InlineData("5,")]
    [InlineData("1,2,3")]
    [InlineData("٣٠")] // ASCII dışı rakam
    [InlineData("99999999999999999999")]
    public void GecersizAktsMetniReddedilir(string? metin)
    {
        Assert.False(MufredatAktiflestirmeKurallari.AktsAyristir(metin, out _));
    }

    [Fact]
    public void FazlaOndalikliAktsAyristirilirAmaEksiklerReddeder()
    {
        Assert.True(MufredatAktiflestirmeKurallari.AktsAyristir("240,125", out var akts));
        Assert.Contains(MufredatAktiflestirmeKurallari.Eksikler(7, akts, Rapor()), e => e.Contains("ondalık basamağı"));
    }
}
