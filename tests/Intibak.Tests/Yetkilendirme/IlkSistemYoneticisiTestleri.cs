using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Intibak.Tests.Yetkilendirme;

// `ilk-sistem-yoneticisi` komutu: kullanıcı ve rol deposu bellekte, SQL Server'a bağlanılmaz. Her sınama temiz bir kurulumdur
// (hiç sistem yöneticisi yok), bu yüzden her biri kendi uygulamasını kurar.
public class IlkSistemYoneticisiTestleri
{
    private const string Parola = BellekKimlikUygulamasi.TestParolasi;
    private const string YoneticiNo = "90001";

    private static async Task<(int Kod, string Cikti, int ParolaIstemi)> KomutAsync(BellekKimlikUygulamasi uygulama, string[] argumanlar,
        string? parola = Parola, string? tekrar = null)
    {
        var cikti = new StringWriter();
        var okunan = new Queue<string?>([parola, tekrar ?? parola]);
        var istem = 0;
        var kod = await IlkSistemYoneticisiKomutu.CalistirAsync(uygulama.Services, argumanlar, _ => { istem++; return okunan.Dequeue(); }, cikti);
        return (kod, cikti.ToString(), istem);
    }

    // ---- Başarılı kurulum ----

    [Fact]
    public async Task TemizKurulumda_IlkYoneticiOlusur_YalnizcaSistemYoneticisiRoluVerilir()
    {
        using var uygulama = new BellekKimlikUygulamasi();

        var (kod, cikti, _) = await KomutAsync(uygulama, [YoneticiNo, "Test Yönetici"]);

        Assert.Equal(0, kod);
        Assert.Contains(YoneticiNo, cikti);
        Assert.Equal([Roller.SistemYoneticisi], uygulama.Depo.RolleriOku(YoneticiNo));
        Assert.Equal([YoneticiNo], uygulama.Depo.RoldekiKullanicilar(Roller.SistemYoneticisi));
        foreach (var rol in Roller.Tumu.Where(r => r != Roller.SistemYoneticisi))
        {
            Assert.DoesNotContain(YoneticiNo, uygulama.Depo.RoldekiKullanicilar(rol));
        }
    }

    [Fact]
    public async Task OlusanHesapDogruParolayla_DogrulanirVeGirisYapabilir()
    {
        using var uygulama = new BellekKimlikUygulamasi();
        Assert.Equal(0, (await KomutAsync(uygulama, [YoneticiNo, "Test Yönetici"])).Kod);

        using (var kapsam = uygulama.Services.CreateScope())
        {
            var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
            var kullanici = (await kullanicilar.FindByNameAsync(YoneticiNo))!;
            Assert.Equal("Test Yönetici", kullanici.AdSoyad);
            Assert.True(await kullanicilar.CheckPasswordAsync(kullanici, Parola));
            Assert.False(await kullanicilar.CheckPasswordAsync(kullanici, Parola + "x"));
        }

        using var istemci = uygulama.CerezliIstemci();
        var yanit = await BellekKimlikUygulamasi.GirisYapAsync(istemci, YoneticiNo);
        Assert.Equal("/Yonetim", yanit.Headers.Location?.OriginalString); // sistem yöneticisi yönetim alanına yönlenir
    }

    [Fact]
    public async Task HesapOlusturmaDenetimKaydi_MevcutTurle_KonsolAktoruyle_ParolasizYazilir()
    {
        using var uygulama = new BellekKimlikUygulamasi();

        var (kod, cikti, _) = await KomutAsync(uygulama, [YoneticiNo, "Test Yönetici"]);

        Assert.Equal(0, kod);
        var girdi = Assert.Single(uygulama.Denetim.Girdiler);
        Assert.Equal(IslemTuru.PersonelHesabiOlusturuldu, girdi.Tur);
        Assert.Equal(13, (int)girdi.Tur);
        Assert.Equal("Konsol", girdi.Aktor.Rol);
        Assert.Null(girdi.Aktor.Id);
        Assert.Contains(Roller.SistemYoneticisi, girdi.AyrintiJson);
        Assert.Contains(IlkSistemYoneticisiKurallari.Kaynak, girdi.AyrintiJson);

        // Parola; çıktıda, denetimde ve günlükte yok.
        Assert.DoesNotContain(Parola, cikti);
        Assert.DoesNotContain(Parola, girdi.AyrintiJson);
        Assert.DoesNotContain(Parola, girdi.Aktor.Ad);
        Assert.DoesNotContain(uygulama.Gunlukler.Iletiler, ileti => ileti.Contains(Parola));
    }

    // ---- Tek seferlik: ikinci çalıştırma ----

    [Fact]
    public async Task IkinciCalistirma_Reddedilir_ParolaSorulmaz_HesapEklenmez()
    {
        using var uygulama = new BellekKimlikUygulamasi();
        Assert.Equal(0, (await KomutAsync(uygulama, [YoneticiNo, "Test Yönetici"])).Kod);

        var (kod, cikti, parolaIstemi) = await KomutAsync(uygulama, ["90002", "İkinci Yönetici"]);

        Assert.Equal(1, kod);
        Assert.Contains("ikinci bir yönetici oluşturulamaz", cikti);
        Assert.Equal(0, parolaIstemi); // parola istenmeden reddedilir
        Assert.False(uygulama.Depo.Var("90002"));
        Assert.Equal([YoneticiNo], uygulama.Depo.RoldekiKullanicilar(Roller.SistemYoneticisi));
        Assert.Single(uygulama.Denetim.Girdiler); // reddedilen deneme yeni denetim türü yaratmaz, hesap kaydı da yazmaz
    }

    [Fact]
    public async Task BaskaYoldanAcilmisYoneticiVarsa_Reddedilir()
    {
        using var uygulama = new BellekKimlikUygulamasi();
        await uygulama.HesapOlusturAsync("80001", Roller.SistemYoneticisi);

        var (kod, _, _) = await KomutAsync(uygulama, [YoneticiNo, "Test Yönetici"]);

        Assert.Equal(1, kod);
        Assert.False(uygulama.Depo.Var(YoneticiNo));
        Assert.Empty(uygulama.Denetim.Girdiler);
    }

    [Fact]
    public async Task MevcutHesapYukseltilmez()
    {
        using var uygulama = new BellekKimlikUygulamasi();
        await uygulama.HesapOlusturAsync(YoneticiNo, Roller.KomisyonUyesi);

        var (kod, cikti, _) = await KomutAsync(uygulama, [YoneticiNo, "Test Yönetici"]);

        Assert.Equal(1, kod);
        Assert.Contains("zaten var", cikti);
        Assert.Equal([Roller.KomisyonUyesi], uygulama.Depo.RolleriOku(YoneticiNo));
        Assert.Empty(uygulama.Depo.RoldekiKullanicilar(Roller.SistemYoneticisi));
        Assert.Empty(uygulama.Denetim.Girdiler);
    }

    // ---- Parola ----

    [Theory]
    [InlineData("kisa1!A")]            // 10 karakterden kısa
    [InlineData("kucukharf-1234!")]    // büyük harf yok
    [InlineData("BUYUKHARF-1234!")]    // küçük harf yok
    [InlineData("Rakamsiz-Parola!")]   // rakam yok
    [InlineData("Simgesiz1234Parola")] // harf/rakam dışı karakter yok
    public async Task ZayifParola_Reddedilir_HesapOlusmaz(string zayifParola)
    {
        using var uygulama = new BellekKimlikUygulamasi();

        var (kod, cikti, _) = await KomutAsync(uygulama, [YoneticiNo, "Test Yönetici"], zayifParola);

        Assert.Equal(1, kod);
        Assert.Contains("Parola en az", cikti);
        Assert.DoesNotContain(zayifParola, cikti);
        Assert.False(uygulama.Depo.Var(YoneticiNo));
        Assert.Empty(uygulama.Denetim.Girdiler);
        Assert.DoesNotContain(uygulama.Gunlukler.Iletiler, ileti => ileti.Contains(zayifParola));
    }

    [Theory]
    [InlineData(Parola, "Baska-Parola-2026!")] // tekrar farklı
    [InlineData("", "")]                       // boş
    [InlineData(null, null)]                   // girdi bitmiş (yönlendirilmiş akış)
    public async Task BosVeyaUyusmayanParola_HesapOlusmaz(string? parola, string? tekrar)
    {
        using var uygulama = new BellekKimlikUygulamasi();

        var (kod, cikti, _) = await KomutAsync(uygulama, [YoneticiNo, "Test Yönetici"], parola, tekrar);

        Assert.Equal(1, kod);
        Assert.Contains("hesap oluşturulmadı", cikti);
        Assert.False(uygulama.Depo.Var(YoneticiNo));
        Assert.Empty(uygulama.Denetim.Girdiler);
    }

    // ---- Kullanım: parola argüman olamaz ----

    [Theory]
    [InlineData(null, null, null)]                         // argümansız
    [InlineData(YoneticiNo, null, null)]                   // ad soyad yok
    [InlineData(YoneticiNo, "Test Yönetici", Parola)]      // parola argüman olarak verilmişse kullanım hatası
    public async Task YanlisArgumanSayisi_KullanimHatasi_ArgumanlarYankilanmaz(string? a1, string? a2, string? a3)
    {
        using var uygulama = new BellekKimlikUygulamasi();
        string[] argumanlar = new[] { a1, a2, a3 }.OfType<string>().ToArray();

        var (kod, cikti, parolaIstemi) = await KomutAsync(uygulama, argumanlar);

        Assert.Equal(2, kod);
        Assert.Contains("Kullanım:", cikti);
        Assert.DoesNotContain(Parola, cikti);
        Assert.Equal(0, parolaIstemi);
        Assert.False(uygulama.Depo.Var(YoneticiNo));
        Assert.Empty(uygulama.Denetim.Girdiler);
    }

    [Theory]
    [InlineData("", "Test Yönetici")]
    [InlineData("900 01", "Test Yönetici")]
    [InlineData(YoneticiNo, "   ")]
    public async Task GecersizNumaraVeyaAdSoyad_Reddedilir(string no, string adSoyad)
    {
        using var uygulama = new BellekKimlikUygulamasi();

        var (kod, _, parolaIstemi) = await KomutAsync(uygulama, [no, adSoyad]);

        Assert.Equal(1, kod);
        Assert.Equal(0, parolaIstemi);
        Assert.Empty(uygulama.Denetim.Girdiler);
        Assert.Empty(uygulama.Depo.RoldekiKullanicilar(Roller.SistemYoneticisi));
    }

    // ---- Servis: kontrol ve oluşturma tek işlemde ----

    // Kontrolden sonra, işlem başlamadan hemen önce başka bir komutun yönetici oluşturduğu yarışı taklit eder.
    private sealed class YarisliHesapIslemi(IHesapIslemi gercek, Func<Task> islemdenOnce) : IHesapIslemi
    {
        public int CagriSayisi { get; private set; }

        public async Task<bool> CalistirAsync(Func<Task<bool>> islem)
        {
            CagriSayisi++;
            await islemdenOnce();
            return await gercek.CalistirAsync(islem);
        }
    }

    [Fact]
    public async Task Servis_YoneticiKontroluOlusturmayla_AyniIslemIcindedir()
    {
        using var uygulama = new BellekKimlikUygulamasi();
        using var kapsam = uygulama.Services.CreateScope();
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        var islem = new YarisliHesapIslemi(uygulama.Depo, async () => await uygulama.HesapOlusturAsync("80001", Roller.SistemYoneticisi));
        var servis = new IlkSistemYoneticisiServisi(kullanicilar, islem, uygulama.Denetim, NullLogger<IlkSistemYoneticisiServisi>.Instance);

        var sonuc = await servis.OlusturAsync(YoneticiNo, "Test Yönetici", Parola);

        Assert.False(sonuc.Basarili);
        Assert.Equal(1, islem.CagriSayisi); // kontrol işlemin içinde yapıldı; işlem öncesi bir ön kontrole güvenilmedi
        Assert.Equal(["80001"], uygulama.Depo.RoldekiKullanicilar(Roller.SistemYoneticisi));
        Assert.False(uygulama.Depo.Var(YoneticiNo));
        Assert.Empty(uygulama.Denetim.Girdiler);
    }

    [Fact]
    public async Task Servis_BasariliOlusturma_TekIslemdeYapilir_BaskaRolVermez()
    {
        using var uygulama = new BellekKimlikUygulamasi();
        using var kapsam = uygulama.Services.CreateScope();
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        var islem = new YarisliHesapIslemi(uygulama.Depo, () => Task.CompletedTask);
        var servis = new IlkSistemYoneticisiServisi(kullanicilar, islem, uygulama.Denetim, NullLogger<IlkSistemYoneticisiServisi>.Instance);

        Assert.False(await servis.YoneticiVarMiAsync());
        var sonuc = await servis.OlusturAsync(YoneticiNo, "Test Yönetici", Parola);

        Assert.True(sonuc.Basarili);
        Assert.Equal(1, islem.CagriSayisi);
        Assert.Equal([Roller.SistemYoneticisi], uygulama.Depo.RolleriOku(YoneticiNo));
        Assert.True(await servis.YoneticiVarMiAsync());
        Assert.DoesNotContain(sonuc.Iletiler, ileti => ileti.Contains(Parola));
    }

    [Fact]
    public async Task Servis_IdentityParolayiReddederseDenetimYazilmaz()
    {
        using var uygulama = new BellekKimlikUygulamasi();
        using var kapsam = uygulama.Services.CreateScope();
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        var servis = new IlkSistemYoneticisiServisi(kullanicilar, uygulama.Depo, uygulama.Denetim, NullLogger<IlkSistemYoneticisiServisi>.Instance);

        var sonuc = await servis.OlusturAsync(YoneticiNo, "Test Yönetici", "zayif");

        Assert.False(sonuc.Basarili);
        Assert.False(uygulama.Depo.Var(YoneticiNo));
        Assert.Empty(uygulama.Denetim.Girdiler);
    }

    // ---- Kurallar ----

    [Fact]
    public void YalnizcaSistemYoneticisiRoluVerilir_PersonelHesapKomutuYonetici_Atayamaz()
    {
        Assert.Equal(Roller.SistemYoneticisi, IlkSistemYoneticisiKurallari.VerilenRol);
        Assert.DoesNotContain(Roller.SistemYoneticisi, PersonelHesapKurallari.AtanabilirRoller); // yönetici başka yoldan atanamaz
    }

    [Theory]
    [InlineData("Sentetik-Parola-2026!", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("kisa1!A", false)]
    [InlineData("şifre-çok-türkçe-1", false)] // Identity yalnızca A-Z / a-z sayar
    public void ParolaKurali_IdentityIleAyni(string? parola, bool gecerli)
    {
        Assert.Equal(gecerli, IlkSistemYoneticisiKurallari.ParolaHatasi(parola) is null);
    }

    [Fact]
    public void ParolaUstSiniri_VeIletiParolayiIcermez()
    {
        var cokUzun = "Aa1!" + new string('x', PersonelHesapKurallari.ParolaEnUzun);
        var hata = IlkSistemYoneticisiKurallari.ParolaHatasi(cokUzun);
        Assert.NotNull(hata);
        Assert.DoesNotContain(cokUzun, hata);
        Assert.Null(IlkSistemYoneticisiKurallari.ParolaHatasi("Aa1!" + new string('x', PersonelHesapKurallari.ParolaEnUzun - 4)));
    }

    [Fact]
    public void GirdiHatalari_NumaraVeAdSoyadSiniriPersonelHesaplariylaAyni()
    {
        Assert.Empty(IlkSistemYoneticisiKurallari.GirdiHatalari(YoneticiNo, "Test Yönetici"));
        Assert.Equal(2, IlkSistemYoneticisiKurallari.GirdiHatalari(null, " ").Count);
        Assert.Single(IlkSistemYoneticisiKurallari.GirdiHatalari("90 001", "Test"));
        Assert.Single(IlkSistemYoneticisiKurallari.GirdiHatalari(new string('1', PersonelHesapKurallari.KullaniciAdiEnUzun + 1), "Test"));
        Assert.Single(IlkSistemYoneticisiKurallari.GirdiHatalari(YoneticiNo, new string('a', PersonelHesapKurallari.AdSoyadEnUzun + 1)));
    }
}
