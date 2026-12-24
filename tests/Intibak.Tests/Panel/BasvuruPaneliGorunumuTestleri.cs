using Intibak.Web.Domain;
using Intibak.Web.Services.Panel;
using Intibak.Web.ViewModels;

namespace Intibak.Tests.Panel;

// Bölüm panelinin sayfa modelleri; veritabanı kullanılmaz, veriler sentetiktir.
public class BasvuruPaneliGorunumuTestleri
{
    private static readonly Donem Guz = new() { Id = 1, AkademikYil = 2026, Tur = DonemTuru.Guz };

    private static ListeKaydi Kayit(int id, string ad, BasvuruDurumu durum = BasvuruDurumu.Yeni, int gun = 1, string? no = null) =>
        new(id, $"M-2026-{id:00000}", no ?? $"10000{id:0000}", ad, "Sentetik Üniversite", new DateTime(2026, 10, gun, 9, 0, 0, DateTimeKind.Utc), durum);

    // ---- Durumlar ----

    [Fact]
    public void PersonelDurumAdlari_TaslakGosterilmez()
    {
        Assert.Equal(["Yeni", "İnceleniyor", "Karar hazır", "Üst yazı hazır", "Dekanlığa gönderildi"],
            BasvuruPaneliGorunumu.ListelenenDurumlar.Select(BasvuruPaneliGorunumu.DurumAdi));
        Assert.DoesNotContain(BasvuruDurumu.Taslak, BasvuruPaneliGorunumu.ListelenenDurumlar);
        Assert.Throws<ArgumentOutOfRangeException>(() => BasvuruPaneliGorunumu.DurumAdi(BasvuruDurumu.Taslak));
    }

    // ---- Dönemler ----

    [Fact]
    public void GuncelDonemSayilariTaslagiIcermez()
    {
        var sayimlar = new[]
        {
            new DonemSayimi(1, 2026, DonemTuru.Guz, BasvuruDurumu.Yeni, 3),
            new DonemSayimi(1, 2026, DonemTuru.Guz, BasvuruDurumu.Inceleniyor, 2),
            new DonemSayimi(1, 2026, DonemTuru.Guz, BasvuruDurumu.KararHazir, 1),
            new DonemSayimi(1, 2026, DonemTuru.Guz, BasvuruDurumu.UstYaziHazir, 1),
            new DonemSayimi(1, 2026, DonemTuru.Guz, BasvuruDurumu.Taslak, 9),
        };

        var m = BasvuruPaneliGorunumu.Donemler(sayimlar, (2026, DonemTuru.Guz));

        Assert.Equal(new DonemOzeti(1, "2026–2027 Güz", 7, 3, 2, 1), m.Guncel);
        Assert.Empty(m.Arsiv);
    }

    [Fact]
    public void GuncelDonemdeBasvuruYoksaSifirVeKimliksiz()
    {
        var m = BasvuruPaneliGorunumu.Donemler([new DonemSayimi(5, 2025, DonemTuru.Bahar, BasvuruDurumu.Yeni, 4)], (2026, DonemTuru.Guz));

        Assert.Equal(new DonemOzeti(null, "2026–2027 Güz", 0, 0, 0, 0), m.Guncel);
        var yil = Assert.Single(m.Arsiv);
        Assert.Equal("2025–2026", yil.Ad);
        Assert.Equal(5, Assert.Single(yil.Donemler).DonemId);
    }

    [Fact]
    public void ArsivAkademikYillaraGoreYenidenEskiye_YilIcindeGuzSonraBahar()
    {
        var sayimlar = new[]
        {
            new DonemSayimi(2, 2024, DonemTuru.Bahar, BasvuruDurumu.KararHazir, 1),
            new DonemSayimi(3, 2025, DonemTuru.Bahar, BasvuruDurumu.KararHazir, 1),
            new DonemSayimi(4, 2025, DonemTuru.Guz, BasvuruDurumu.DekanligaGonderildi, 2),
            new DonemSayimi(1, 2024, DonemTuru.Guz, BasvuruDurumu.DekanligaGonderildi, 1),
        };

        var m = BasvuruPaneliGorunumu.Donemler(sayimlar, (2026, DonemTuru.Guz));

        Assert.Equal(["2025–2026", "2024–2025"], m.Arsiv.Select(y => y.Ad));
        Assert.Equal(["2025–2026 Güz", "2025–2026 Bahar"], m.Arsiv[0].Donemler.Select(d => d.Ad));
        Assert.Equal(2, m.Arsiv[0].Donemler[0].Toplam);
    }

    // ---- Liste ----

    [Fact]
    public void ListedeTaslakYok_ToplamTaslagiSaymaz()
    {
        var m = BasvuruPaneliGorunumu.Liste(Guz, [Kayit(1, "Ali Veli"), Kayit(2, "Taslak Sahibi", BasvuruDurumu.Taslak)], null, null);

        Assert.Equal(1, m.Toplam);
        Assert.Equal(["M-2026-00001"], m.Satirlar.Select(s => s.BasvuruNo));
        Assert.Equal("2026–2027 Güz", m.DonemAdi);
    }

    [Theory]
    [InlineData("ismail", true)]   // İ ↔ i
    [InlineData("IŞIK", true)]     // ı ↔ I
    [InlineData("ışık", true)]
    [InlineData("isik", false)]    // Türkçe harf ayrı harftir
    [InlineData("  ışık  ", true)] // kırpılır
    [InlineData("işık", false)]    // I'nın küçüğü ı'dır, i değil
    [InlineData("100000007", true)]
    [InlineData("m-2026-00007", true)]
    [InlineData("Veli", false)]
    public void AramaTurkceHarfKurallariylaYapilir(string ara, bool bulunur)
    {
        var m = BasvuruPaneliGorunumu.Liste(Guz, [Kayit(7, "İsmail Işık")], ara, null);
        Assert.Equal(bulunur, m.Satirlar.Count == 1);
    }

    [Fact]
    public void DurumSuzgeciUygulanir_TaslakSuzgeciTaslagiGetirmez()
    {
        var kayitlar = new[]
        {
            Kayit(1, "A", BasvuruDurumu.Yeni), Kayit(2, "B", BasvuruDurumu.Inceleniyor), Kayit(3, "C", BasvuruDurumu.Taslak),
        };

        Assert.Equal(["M-2026-00002"], BasvuruPaneliGorunumu.Liste(Guz, kayitlar, null, BasvuruDurumu.Inceleniyor).Satirlar.Select(s => s.BasvuruNo));

        var taslakSuzgeci = BasvuruPaneliGorunumu.Liste(Guz, kayitlar, null, BasvuruDurumu.Taslak);
        Assert.Null(taslakSuzgeci.Durum); // geçersiz süzgeç yok sayılır
        Assert.DoesNotContain(taslakSuzgeci.Satirlar, s => s.BasvuruNo == "M-2026-00003");
    }

    [Fact]
    public void EnEskiGonderilenEnUstte()
    {
        var m = BasvuruPaneliGorunumu.Liste(Guz, [Kayit(1, "A", gun: 20), Kayit(2, "B", gun: 3), Kayit(3, "C", gun: 11)], null, null);
        Assert.Equal(["M-2026-00002", "M-2026-00003", "M-2026-00001"], m.Satirlar.Select(s => s.BasvuruNo));
    }

    // ---- Ayrıntı ----

    private static MuafiyetBasvurusu Basvuru(MuafiyetTalebiTuru talep, BasvuruDurumu durum = BasvuruDurumu.Yeni)
    {
        var ogrenci = new Kullanici { Id = "o1", UserName = "100000001", AdSoyad = "Sentetik Öğrenci" };
        var b = new MuafiyetBasvurusu
        {
            Id = 5, BasvuruNo = "M-2026-00005", OgrenciKullaniciId = ogrenci.Id, Ogrenci = ogrenci, Durum = durum,
            DonemId = 1, Donem = Guz, TalepTuru = talep, KayitSekli = GirisTuru.DikeyGecis, OgretimTuru = OgretimTuru.Normal,
            TalepGerekcesi = talep == MuafiyetTalebiTuru.SecilenDersler ? "Sentetik gerekçe" : null,
        };
        b.Belgeler.Add(new Belge { Id = 40, Tur = BelgeTuru.DersIcerigi, OrijinalAd = "icerik.pdf", DepoAdi = "x", Sha256 = "x" });
        b.Belgeler.Add(new Belge { Id = 41, Tur = BelgeTuru.Transkript, OrijinalAd = "transkript.pdf", DepoAdi = "x", Sha256 = "x" });
        b.TranskriptDersleri.Add(new TranskriptDersi { Id = 3, Kod = "C3", Ad = "Üçüncü", Kredi = 2.5m, Akts = null, HaftalikSaat = 3, HarfNotu = HarfNotu.FF, Sira = 3 });
        b.TranskriptDersleri.Add(new TranskriptDersi { Id = 1, Kod = "C1", Ad = "Birinci", Kredi = 3, Akts = 5, HarfNotu = HarfNotu.BB, Sira = 1, IcerikBelgeId = 40, MuafiyetIsteniyor = true });
        b.TranskriptDersleri.Add(new TranskriptDersi { Id = 2, Kod = "C2", Ad = "İkinci", Kredi = 3, Akts = 4.5m, HarfNotu = HarfNotu.NotsuzBasarili, Sira = 2, YabanciDil = true });
        return b;
    }

    [Fact]
    public void TumUygunDerslerdeBasarisizOlmayanlarTalepEdilmisSayilir()
    {
        var m = BasvuruPaneliGorunumu.Ayrinti(Basvuru(MuafiyetTalebiTuru.TumUygunDersler), null);

        Assert.Equal(["C1", "C2", "C3"], m.Dersler.Select(d => d.Kod)); // transkript sırasıyla
        Assert.Equal(["Talep edildi", "Talep edildi", "Başarısız; talep dışı"], m.Dersler.Select(d => d.Talep));
        Assert.Equal(2, m.TalepEdilenSayisi);
        Assert.Equal("Uygun olan tüm derslerden muafiyet istendi.", m.TalepAciklamasi);
        Assert.Null(m.TalepGerekcesi);
    }

    [Fact]
    public void SecilenDerslerdeYalnizcaIsaretlenenlerTalepEdilmisSayilir()
    {
        var m = BasvuruPaneliGorunumu.Ayrinti(Basvuru(MuafiyetTalebiTuru.SecilenDersler), null);

        Assert.Equal(["Talep edildi", "Talep edilmedi", "Başarısız; talep dışı"], m.Dersler.Select(d => d.Talep));
        Assert.Equal(1, m.TalepEdilenSayisi);
        Assert.Equal("Sentetik gerekçe", m.TalepGerekcesi);
    }

    [Fact]
    public void DersBilgileriBicimlenir()
    {
        var d = BasvuruPaneliGorunumu.Ayrinti(Basvuru(MuafiyetTalebiTuru.TumUygunDersler), null).Dersler;

        Assert.Equal(("3", "5", "BB", "icerik.pdf"), (d[0].Kredi, d[0].Akts, d[0].Not, d[0].IcerikBelgeAdi));
        Assert.Equal(("4,5", "Notsuz başarılı", true), (d[1].Akts, d[1].Not, d[1].YabanciDil));
        Assert.Equal(("2,5", "—", (string?)null), (d[2].Kredi, d[2].Akts, d[2].IcerikBelgeAdi));
    }

    [Fact]
    public void HaftalikSaatGosterilir_YoksaCizgi() // R8
    {
        var d = BasvuruPaneliGorunumu.Ayrinti(Basvuru(MuafiyetTalebiTuru.TumUygunDersler), null).Dersler;

        Assert.Equal(["—", "—", "3"], d.Select(x => x.HaftalikSaat));
    }

    [Fact]
    public void OgrenciVeKayitBilgileriGelir_TelefonAlaniYok()
    {
        var profil = new OgrenciProfili { KullaniciId = "o1", CepTelefonu = "05550000000", GirisTuru = GirisTuru.Yks, GirisYili = 2024 };

        var m = BasvuruPaneliGorunumu.Ayrinti(Basvuru(MuafiyetTalebiTuru.TumUygunDersler), profil);

        Assert.Equal(("Sentetik Öğrenci", "100000001", "YKS (ÖSYS)", (short?)2024), (m.AdSoyad, m.OgrenciNo, m.GirisTuru, m.GirisYili));
        Assert.Equal(("Dikey geçiş (DGS)", "Normal öğretim"), (m.KayitSekli, m.OgretimTuru));
        Assert.Equal("2026–2027 Güz", m.DonemAdi);
        Assert.DoesNotContain(typeof(BasvuruAyrintisiViewModel).GetProperties(), p => p.Name.Contains("Telefon"));
    }

    [Fact]
    public void BelgelerTureGoreSiralanirVeKontrolDurumuYazilir()
    {
        var m = BasvuruPaneliGorunumu.Ayrinti(Basvuru(MuafiyetTalebiTuru.TumUygunDersler), null);

        Assert.Equal(["transkript.pdf", "icerik.pdf"], m.Belgeler.Select(b => b.Ad));
        Assert.Equal("Transkript", m.Belgeler[0].Tur);
        Assert.Equal("Otomatik kontrol yapılmadı", m.Belgeler[0].Kontrol);
    }

    [Fact]
    public void TaslakAyrintisiKurulmaz()
    {
        Assert.Throws<InvalidOperationException>(() =>
            BasvuruPaneliGorunumu.Ayrinti(Basvuru(MuafiyetTalebiTuru.TumUygunDersler, BasvuruDurumu.Taslak), null));
    }
}
