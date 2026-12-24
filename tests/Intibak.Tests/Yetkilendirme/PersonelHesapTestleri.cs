using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Yetkilendirme;

// personel-hesap komutu ve servisi; kullanıcılar bellekte ve sentetiktir. Sınıftaki testler sırayla çalışır ve aynı depoyu
// paylaşır; bu yüzden her test kendi numaralarını kullanır.
public class PersonelHesapTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    private const string Parola = BellekKimlikUygulamasi.TestParolasi;

    private async Task<(int Kod, string Cikti)> KomutAsync(string[] argumanlar, string? parola = Parola, string? tekrar = null)
    {
        var cikti = new StringWriter();
        var okunan = new Queue<string?>([parola, tekrar ?? parola]);
        var kod = await PersonelHesapKomutu.CalistirAsync(uygulama.Services, argumanlar, _ => okunan.Dequeue(), cikti);
        return (kod, cikti.ToString());
    }

    private async Task<IList<string>> RollerAsync(string kullaniciAdi)
    {
        using var kapsam = uygulama.Services.CreateScope();
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        return await kullanicilar.GetRolesAsync((await kullanicilar.FindByNameAsync(kullaniciAdi))!);
    }

    private async Task<string?> DamgaAsync(string kullaniciAdi)
    {
        using var kapsam = uygulama.Services.CreateScope();
        return (await kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>().FindByNameAsync(kullaniciAdi))!.SecurityStamp;
    }

    // ---- Ekleme ----

    [Theory]
    [InlineData("30001", Roller.KomisyonUyesi)]
    [InlineData("30002", Roller.BolumBaskani)]
    public async Task PersonelHesabiOlusturulur(string no, string rol)
    {
        var (kod, cikti) = await KomutAsync(["ekle", no, "Test Personel", rol]);

        Assert.Equal(0, kod);
        Assert.Contains($"Hesap oluşturuldu: {no} ({rol}).", cikti);
        Assert.Equal([rol], await RollerAsync(no));
    }

    [Theory]
    [InlineData(Roller.Ogrenci)]
    [InlineData(Roller.SistemYoneticisi)]
    [InlineData("Yonetici")]
    public async Task KomutOgrenciVeSistemYoneticisiRoluAtayamaz(string rol)
    {
        var no = $"3001{rol.Length}";
        var (kod, cikti) = await KomutAsync(["ekle", no, "Test Personel", rol]);

        Assert.Equal(1, kod);
        Assert.Contains("bu komutla atanamaz", cikti);
        Assert.False(uygulama.Depo.Var(no));
    }

    [Fact]
    public async Task ParolalarUyusmazsaHesapOlusturulmaz()
    {
        var (kod, cikti) = await KomutAsync(["ekle", "30020", "Test Personel", Roller.KomisyonUyesi], Parola, "Baska-Parola-2026!");

        Assert.Equal(1, kod);
        Assert.Contains("hesap oluşturulmadı", cikti);
        Assert.False(uygulama.Depo.Var("30020"));
    }

    [Fact]
    public async Task ZayifParolaIdentityKurallarindanGecmez()
    {
        var (kod, _) = await KomutAsync(["ekle", "30021", "Test Personel", Roller.KomisyonUyesi], "kisa", "kisa");

        Assert.Equal(1, kod);
        Assert.False(uygulama.Depo.Var("30021"));
    }

    [Fact]
    public async Task VarOlanNumarayaIkinciHesapAcilmaz()
    {
        await uygulama.HesapOlusturAsync("30022", Roller.Ogrenci);
        var (kod, cikti) = await KomutAsync(["ekle", "30022", "Test Personel", Roller.KomisyonUyesi]);

        Assert.Equal(1, kod);
        Assert.Contains("zaten var", cikti);
        Assert.Equal([Roller.Ogrenci], await RollerAsync("30022"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("sil 30030")]
    [InlineData("ekle 30030")]
    public async Task HataliKullanimdaYardimGosterilir(string argumanlar)
    {
        var (kod, cikti) = await KomutAsync(argumanlar.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(2, kod);
        Assert.Contains("Kullanım:", cikti);
    }

    [Fact]
    public async Task ParolaCiktiyaVeGunluklereYazilmaz()
    {
        const string ozelParola = "Gunluge-Yazilmamali-7319!";
        var (kod, cikti) = await KomutAsync(["ekle", "30040", "Test Personel", Roller.KomisyonUyesi], ozelParola);
        var (hataKodu, hataCiktisi) = await KomutAsync(["ekle", "30041", "Test Personel", Roller.KomisyonUyesi], ozelParola, ozelParola + "x");

        Assert.Equal(0, kod);
        Assert.Equal(1, hataKodu);
        Assert.DoesNotContain(ozelParola, cikti);
        Assert.DoesNotContain(ozelParola, hataCiktisi);
        Assert.Contains(uygulama.Gunlukler.Iletiler, i => i.Contains("Personel hesabı oluşturuldu: 30040"));
        Assert.DoesNotContain(uygulama.Gunlukler.Iletiler, i => i.Contains(ozelParola));
    }

    // ---- Tek başkan (Md. 24) ----

    [Fact]
    public async Task YeniBaskanAtanincaOncekiBaskanUyeOlur_HicbirZamanIkiBaskanOlmaz()
    {
        Assert.Equal(0, (await KomutAsync(["ekle", "30050", "Birinci Başkan", Roller.KomisyonBaskani])).Kod);
        Assert.Equal(["30050"], uygulama.Depo.RoldekiKullanicilar(Roller.KomisyonBaskani));
        var damga = await DamgaAsync("30050");

        var (kod, cikti) = await KomutAsync(["ekle", "30051", "İkinci Başkan", Roller.KomisyonBaskani]);

        Assert.Equal(0, kod);
        Assert.Contains("Önceki komisyon başkanı 30050 komisyon üyesi yapıldı.", cikti);
        Assert.Equal(["30051"], uygulama.Depo.RoldekiKullanicilar(Roller.KomisyonBaskani));
        Assert.Equal([Roller.KomisyonUyesi], await RollerAsync("30050"));
        Assert.NotEqual(damga, await DamgaAsync("30050")); // açık oturumu yeni rolü alır

        // Rol değiştirerek başkan yapmak da öncekini üyeye çevirir.
        Assert.Equal(0, (await KomutAsync(["rol", "30050", Roller.KomisyonBaskani])).Kod);
        Assert.Equal(["30050"], uygulama.Depo.RoldekiKullanicilar(Roller.KomisyonBaskani));
        Assert.Equal([Roller.KomisyonUyesi], await RollerAsync("30051"));
    }

    // ---- Rol değiştirme ----

    [Fact]
    public async Task PersonelRoluDegisir_DamgaYenilenir()
    {
        await uygulama.HesapOlusturAsync("30060", Roller.KomisyonUyesi);
        var damga = await DamgaAsync("30060");

        var (kod, _) = await KomutAsync(["rol", "30060", Roller.BolumBaskani]);

        Assert.Equal(0, kod);
        Assert.Equal([Roller.BolumBaskani], await RollerAsync("30060"));
        Assert.NotEqual(damga, await DamgaAsync("30060"));
    }

    [Theory]
    [InlineData("30070", Roller.Ogrenci)]
    [InlineData("30071", Roller.SistemYoneticisi)]
    public async Task OgrenciVeSistemYoneticisiHesabininRoluDegistirilemez(string no, string rol)
    {
        await uygulama.HesapOlusturAsync(no, rol);

        var (kod, cikti) = await KomutAsync(["rol", no, Roller.KomisyonBaskani]);

        Assert.Equal(1, kod);
        Assert.Contains("personel hesabı yok", cikti);
        Assert.Equal([rol], await RollerAsync(no));
    }

    [Theory]
    [InlineData(Roller.Ogrenci)]
    [InlineData(Roller.SistemYoneticisi)]
    public async Task PersoneleOgrenciVeSistemYoneticisiRoluVerilemez(string rol)
    {
        var no = $"3008{rol.Length % 10}";
        await uygulama.HesapOlusturAsync(no, Roller.KomisyonUyesi);

        var (kod, _) = await KomutAsync(["rol", no, rol]);

        Assert.Equal(1, kod);
        Assert.Equal([Roller.KomisyonUyesi], await RollerAsync(no));
    }

    [Fact]
    public async Task OlmayanHesabinRoluDegistirilemez()
    {
        var (kod, cikti) = await KomutAsync(["rol", "39999", Roller.KomisyonUyesi]);
        Assert.Equal(1, kod);
        Assert.Contains("personel hesabı yok", cikti);
    }
}
