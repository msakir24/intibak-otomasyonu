using Intibak.Web.Domain;
using Intibak.Web.Services.Ciktilar;

namespace Intibak.Tests.Basvuru;

public sealed class DilekceVerisiTestleri
{
    [Theory]
    [InlineData(MuafiyetTalebiTuru.TumUygunDersler, 2)]
    [InlineData(MuafiyetTalebiTuru.SecilenDersler, 1)]
    public void DilekcedekiDerslerBasvuruTalebiyleAyniVeTurkce(MuafiyetTalebiTuru tur, int beklenen)
    {
        var ogrenci = new Kullanici { Id = "sentetik", UserName = "000123456", AdSoyad = "Çağla Şahin" };
        var profil = new OgrenciProfili { KullaniciId = ogrenci.Id, CepTelefonu = "5551234567", GirisTuru = GirisTuru.DikeyGecis,
            GirisYili = 2026, OgretimTuru = OgretimTuru.Normal };
        var basvuru = new MuafiyetBasvurusu { BasvuruNo = "M-2026-00001", OgrenciKullaniciId = ogrenci.Id,
            TalepTuru = tur, TalepGerekcesi = "Bölüm zorunluluğu", GeldigiUniversite = "İstanbul Üniversitesi",
            GeldigiFakulteProgram = "Mühendislik / Bilgisayar" };
        TranskriptDersi[] dersler =
        [
            new() { Id = 3, Sira = 3, Kod = "BİL103", Ad = "Başarısız Ders", HarfNotu = HarfNotu.FF, MuafiyetIsteniyor = true },
            new() { Id = 2, Sira = 2, Kod = "BİL102", Ad = "Çizge Kuramı", HarfNotu = HarfNotu.BA },
            new() { Id = 1, Sira = 1, Kod = "BİL101", Ad = "Gömülü Sistemler", HarfNotu = HarfNotu.AA, MuafiyetIsteniyor = true, Akts = 5.5m },
        ];

        var veri = DilekceVerisi.Olustur(basvuru, ogrenci, profil, dersler);

        Assert.True(veri.Taslak);
        Assert.Null(veri.GonderimTarihi);
        Assert.Equal("Çağla Şahin", veri.AdSoyad);
        Assert.Equal("000123456", veri.OgrenciNo);
        Assert.Equal("5551234567", veri.CepTelefonu);
        Assert.Equal(GirisTuru.DikeyGecis, veri.GirisTuru);
        Assert.Equal(new DilekceDersi("BİL101", "Gömülü Sistemler", 5.5m), veri.Dersler[0]);
        Assert.Equal(beklenen, veri.Dersler.Count);
        Assert.DoesNotContain(veri.Dersler, d => d.Kod == "BİL103");
        Assert.Equal(tur == MuafiyetTalebiTuru.SecilenDersler ? basvuru.TalepGerekcesi : null, veri.Gerekce);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public void GonderilenDilekceTurkiyeTarihiniVeKaydedilenGirisTurunuKullanir(DateTimeKind zamanTuru)
    {
        var ogrenci = new Kullanici { Id = "sentetik", UserName = "10001", AdSoyad = "Öğrenci" };
        var profil = new OgrenciProfili { KullaniciId = ogrenci.Id, CepTelefonu = "5551234567", GirisTuru = GirisTuru.Yks,
            GirisYili = 2025, OgretimTuru = OgretimTuru.Normal };
        var basvuru = new MuafiyetBasvurusu { BasvuruNo = "M-2026-00001", OgrenciKullaniciId = ogrenci.Id,
            Durum = BasvuruDurumu.Yeni, GonderilmeZamani = new DateTime(2026, 12, 31, 21, 15, 0, zamanTuru),
            KayitSekli = GirisTuru.MerkeziYerlestirme, OgretimTuru = OgretimTuru.Normal };

        var veri = DilekceVerisi.Olustur(basvuru, ogrenci, profil, []);

        Assert.False(veri.Taslak);
        Assert.Equal(new DateOnly(2027, 1, 1), veri.GonderimTarihi);
        Assert.Equal(GirisTuru.MerkeziYerlestirme, veri.GirisTuru);
    }
}
