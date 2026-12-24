using System.Text;
using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;
using static Intibak.Tests.YazOkulu.YazOkuluTestVerisi;

namespace Intibak.Tests.YazOkulu;

/// <summary>Taban puan seçimi (kabul testi 8) ve CSV aktarımı. Kodlar, adlar ve puanlar sentetiktir; ÖSYM verisi değildir.</summary>
public class TabanPuanTestleri
{
    private static OsymSatiri Satir(short yil, string kod, decimal? puan, string universite = "Sentetik A", string program = "Program X",
        OsymUniversiteTuru tur = OsymUniversiteTuru.Devlet, OsymPuanTuru puanTuru = OsymPuanTuru.Say,
        OsymOgretimTuru ogretim = OsymOgretimTuru.Normal, OsymBursDurumu? burs = null) =>
        new(yil * 10, yil, kod, universite, null, program, tur, puanTuru, ogretim, burs, puan);

    // ---- Sınav ----

    [Theory]
    [InlineData(GirisTuru.DikeyGecis, OsymSinavi.Dgs)]
    [InlineData(GirisTuru.Yks, OsymSinavi.Yks)]
    [InlineData(GirisTuru.KurumlarArasiYatayGecis, OsymSinavi.Yks)]
    [InlineData(GirisTuru.KurumIciYatayGecis, OsymSinavi.Yks)]
    [InlineData(GirisTuru.MerkeziYerlestirme, OsymSinavi.Yks)]
    [InlineData(GirisTuru.Af, OsymSinavi.Yks)]
    public void YalnizcaDgsIleGelendeDgsPuaniEsastir(GirisTuru giris, OsymSinavi beklenen) => Assert.Equal(beklenen, TabanPuanSecimi.Sinav(giris));

    // ---- Kendi programı ----

    [Fact]
    public void YuklenmemisYilinPuaniKomsuYillardanDoldurulmaz()
    {
        OsymSatiri[] satirlar = [Satir(2024, "K1", 300m), Satir(2026, "K1", 320m)];
        Assert.Equal(SecilenPuan.Yok, TabanPuanSecimi.KendiPuan(2025, "K1", satirlar, Ayar));
        Assert.Equal(new SecilenPuan(300m, 2024, 20240, TabanPuanKaynagi.OgrencininYili), TabanPuanSecimi.KendiPuan(2024, "K1", satirlar, Ayar));
    }

    [Fact]
    public void KendiProgramKoduBilinmiyorsaVeyaPuanBossaPuanYok()
    {
        Assert.Equal(SecilenPuan.Yok, TabanPuanSecimi.KendiPuan(2024, null, [Satir(2024, "K1", 300m)], Ayar));
        Assert.Equal(SecilenPuan.Yok, TabanPuanSecimi.KendiPuan(2024, "K1", [Satir(2024, "K1", null)], Ayar));
    }

    [Fact]
    public void KendiProgramindaNormalOgretimEsastir()
    {
        OsymSatiri[] satirlar = [Satir(2024, "K1", 300m), Satir(2024, "K2", 280m, ogretim: OsymOgretimTuru.IkinciOgretim)];
        Assert.Equal(300m, TabanPuanSecimi.KendiPuan(2024, "K2", satirlar, Ayar).Puan);
    }

    // ---- Karşı program ----

    [Fact]
    public void KarsiProgramdaOnceOgrencininYiliSonraYukluEnSonYilKullanilir()
    {
        var secilen = Satir(2026, "P1", 330m);
        OsymSatiri[] satirlar = [Satir(2024, "P1", 310m), Satir(2026, "P1", 330m)];
        Assert.Equal((330m, (short)2026, TabanPuanKaynagi.EnSonYil), Ozet(TabanPuanSecimi.KarsiPuan(2025, secilen, [2024, 2025, 2026], satirlar, Ayar)));
        Assert.Equal((310m, (short)2024, TabanPuanKaynagi.OgrencininYili), Ozet(TabanPuanSecimi.KarsiPuan(2024, secilen, [2024, 2025, 2026], satirlar, Ayar)));
        Assert.Equal(SecilenPuan.Yok, TabanPuanSecimi.KarsiPuan(2025, secilen, [2024, 2025, 2026], satirlar, Ayar with { EnSonYilKullanilir = false }));

        static (decimal?, short?, TabanPuanKaynagi) Ozet(SecilenPuan p) => (p.Puan, p.KaynakYil, p.Kaynak);
    }

    [Fact]
    public void OgrencininYiliYukluDegilseKarsiProgramdaBaskaYilaGecilmez() =>
        Assert.Equal(SecilenPuan.Yok, TabanPuanSecimi.KarsiPuan(2025, Satir(2026, "P1", 330m), [2024, 2026], [Satir(2024, "P1", 310m), Satir(2026, "P1", 330m)], Ayar));

    [Fact]
    public void VakiftaBurssuzPuanEsastirAyarKapaliysaSecilenSatir()
    {
        var burslu = Satir(2024, "V1", 400m, tur: OsymUniversiteTuru.Vakif, burs: OsymBursDurumu.Burslu);
        var burssuz = Satir(2024, "V2", 250m, tur: OsymUniversiteTuru.Vakif, burs: OsymBursDurumu.Burssuz);
        Assert.Equal(250m, TabanPuanSecimi.KarsiPuan(2024, burslu, [2024], [burslu, burssuz], Ayar).Puan);
        Assert.Equal(400m, TabanPuanSecimi.KarsiPuan(2024, burslu, [2024], [burslu, burssuz], Ayar with { VakiftaBurssuzEsas = false }).Puan);
        Assert.Equal(SecilenPuan.Yok, TabanPuanSecimi.KarsiPuan(2024, burslu, [2024], [burslu], Ayar)); // burssuz satır yoksa burslu puan kullanılmaz
    }

    [Fact]
    public void FarkliPuanTuruKarsilastirilmaz() =>
        Assert.Equal(SecilenPuan.Yok, TabanPuanSecimi.KarsiPuan(2024, Satir(2024, "P1", 400m, puanTuru: OsymPuanTuru.Ea), [2024],
            [Satir(2024, "P1", 400m, puanTuru: OsymPuanTuru.Ea)], Ayar));

    [Fact]
    public void KodDegismisseAyniProgramBulunurBelirsizseTahminEdilmez()
    {
        var secilen = Satir(2026, "YENI", 330m);
        Assert.Equal(310m, TabanPuanSecimi.KarsiPuan(2024, secilen, [2024, 2026], [Satir(2024, "ESKI", 310m), secilen], Ayar).Puan);
        Assert.Equal(TabanPuanKaynagi.EnSonYil, TabanPuanSecimi.KarsiPuan(2024, secilen, [2024, 2026],
            [Satir(2024, "ESKI1", 310m), Satir(2024, "ESKI2", 290m), secilen], Ayar).Kaynak);
    }

    // ---- CSV ----

    private const string Baslik = "Program kodu;Üniversite;Üniversite türü;Fakülte / Yüksekokul;Program;Puan türü;Öğretim türü;Burs durumu;En küçük puan\r\n";

    private static (IReadOnlyList<OsymProgramPuani> Programlar, Intibak.Web.Services.MufredatAktarimi.AktarimBildirimleri Bildirimler) Oku(string govde, string baslik = Baslik) =>
        OsymTabanPuanCsv.Oku(Encoding.UTF8.GetBytes(baslik + govde));

    [Fact]
    public void GecerliDosyaOkunur()
    {
        var (programlar, bildirimler) = Oku(
            "S1;Sentetik A;Devlet;Fakülte;Program X;SAY;Normal;;300,12345\r\n" +
            ";;;;;;;;\r\n" +
            "S2;Sentetik B;vakıf;;Program Y;say;İkinci Öğretim;Kısmi burslu;\r\n");
        Assert.False(bildirimler.HataVarMi);
        Assert.Equal(2, programlar.Count);
        Assert.Equal(300.12345m, programlar[0].EnKucukPuan);
        Assert.Null(programlar[0].BursDurumu);
        Assert.Equal((OsymUniversiteTuru.Vakif, OsymOgretimTuru.IkinciOgretim, OsymBursDurumu.KismiBurslu), (programlar[1].UniversiteTuru, programlar[1].OgretimTuru, programlar[1].BursDurumu));
        Assert.Null(programlar[1].BirimAdi);
        Assert.Null(programlar[1].EnKucukPuan); // boş puan: yerleşen yok
    }

    [Theory]
    [InlineData("300,123456")] // yuvarlanmaz
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.234,5")]
    [InlineData("3e2")]
    [InlineData("12345")]
    [InlineData("Dolmadı")]
    public void GecersizPuanDosyayiReddeder(string puan)
    {
        var (programlar, bildirimler) = Oku($"S1;Sentetik A;Devlet;;Program X;SAY;Normal;;{puan}\r\nS2;Sentetik A;Devlet;;Program Y;SAY;Normal;;300\r\n");
        Assert.Empty(programlar);
        var hata = Assert.Single(bildirimler.Tumu);
        Assert.Equal((2, "En küçük puan"), (hata.Satir, hata.Sutun));
    }

    [Theory]
    [InlineData("S1;Sentetik A;Vakıf;;Program X;SAY;Normal;;300")] // vakıfta burs durumu zorunlu
    [InlineData("S1;Sentetik A;Devlet;;Program X;SAY;Normal;Burslu;300")]
    [InlineData("S1;Sentetik A;Özel;;Program X;SAY;Normal;;300")]
    [InlineData("S1;Sentetik A;Devlet;;Program X;MAT;Normal;;300")]
    [InlineData(";Sentetik A;Devlet;;Program X;SAY;Normal;;300")]
    [InlineData("S1;Sentetik A;Devlet;;Program X;SAY;Normal;;300\r\ns1;Sentetik B;Devlet;;Program Y;SAY;Normal;;301")]
    [InlineData("")]
    public void HataliSatirVarsaHicbirSatirDonmez(string govde)
    {
        var (programlar, bildirimler) = Oku(govde);
        Assert.Empty(programlar);
        Assert.True(bildirimler.HataVarMi);
    }

    [Fact]
    public void EksikSutunVeBozukKodlamaReddedilirFazlaSutunUyaridir()
    {
        Assert.Contains("“En küçük puan” sütunu bulunamadı", Assert.Single(Oku("", Baslik.Replace(";En küçük puan", "")).Bildirimler.Tumu).ToString());
        Assert.True(OsymTabanPuanCsv.Oku([0x50, 0xFC, 0x0D, 0x0A]).Bildirimler.HataVarMi);

        var (programlar, bildirimler) = Oku("S1;Sentetik A;Devlet;;Program X;SAY;Normal;;300;50\r\n", Baslik.Replace("\r\n", ";Kontenjan\r\n"));
        Assert.Single(programlar);
        Assert.False(bildirimler.HataVarMi);
        Assert.Single(bildirimler.Tumu);
    }

    // ---- Yükleme ----

    [Theory]
    [InlineData(2026, "tablo.csv", 10, true)]
    [InlineData(2027, "tablo.csv", 10, false)] // gelecek yıl
    [InlineData(2026, "tablo.xlsx", 10, false)]
    [InlineData(2026, null, 10, false)]
    [InlineData(2026, "tablo.csv", 0, false)]
    [InlineData(2026, "tablo.csv", OsymTabanPuanServisi.EnBuyukBoyut, true)]
    [InlineData(2026, "tablo.csv", OsymTabanPuanServisi.EnBuyukBoyut + 1, false)]
    public void YuklemeYilUzantiVeBoyutaGoreDenetlenir(short yil, string? ad, long boyut, bool gecerli) =>
        Assert.Equal(gecerli, OsymTabanPuanServisi.YuklemeHatasi(yil, OsymSinavi.Yks, ad, boyut, 2026) is null);

    [Fact]
    public void TanimsizSinavReddedilir() => Assert.NotNull(OsymTabanPuanServisi.YuklemeHatasi(2026, 0, "tablo.csv", 10, 2026));
}
