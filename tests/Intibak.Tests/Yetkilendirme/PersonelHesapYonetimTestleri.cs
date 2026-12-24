using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Yetkilendirme;
using Intibak.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Yetkilendirme;

// Yönetim ekranının kuralları ve servis davranışı (web katmanı olmadan); kullanıcılar bellekte ve sentetiktir.
public class PersonelHesapYonetimTestleri(BellekKimlikUygulamasi uygulama) : IClassFixture<BellekKimlikUygulamasi>
{
    private static readonly DateTimeOffset Simdi = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private static DenetimAktoru Yonetici(string id = "yonetici-1") => new(id, "60000", Roller.SistemYoneticisi);

    private async Task<T> ServisteAsync<T>(Func<PersonelHesapServisi, Task<T>> islem)
    {
        using var kapsam = uygulama.Services.CreateScope();
        return await islem(kapsam.ServiceProvider.GetRequiredService<PersonelHesapServisi>());
    }

    // ---- Kurallar ----

    [Fact]
    public void KendiHesabinaDokunulamaz_BaskasinaEngelYok()
    {
        Assert.NotNull(PersonelHesapKurallari.DegisiklikEngeli("k1", "k1"));
        Assert.Null(PersonelHesapKurallari.DegisiklikEngeli("k1", "k2"));
        Assert.Null(PersonelHesapKurallari.DegisiklikEngeli(null, "k2")); // konsol: oturumlu hesap yok
    }

    [Theory]
    [InlineData("Sentetik-Parola-2026!", true)]
    [InlineData("kisa1!A", false)]               // 10 karakterden kısa
    [InlineData("kucukharf-1234!", false)]       // büyük harf yok
    [InlineData("BUYUKHARF-1234!", false)]       // küçük harf yok
    [InlineData("Rakamsiz-Parola!", false)]      // rakam yok
    [InlineData("Simgesiz1234Parola", false)]    // harf/rakam dışı karakter yok
    [InlineData("şifre-çok-türkçe-1", false)]    // Identity yalnızca A-Z / a-z sayar; Türkçe harf büyük/küçük harf yerine geçmez
    public void ParolaKurali(string parola, bool gecerli)
    {
        Assert.Equal(gecerli, PersonelHesapKurallari.ParolaHatasi(parola) is null);
    }

    [Fact]
    public void ParolaHatasiIletisiParolayiIcermez()
    {
        const string parola = "kisa";
        Assert.DoesNotContain(parola, PersonelHesapKurallari.ParolaHatasi(parola));
    }

    [Fact]
    public void FormHatalariBirlikteListelenir_ParolaTemizlenir()
    {
        var gecerli = new YeniPersonelHesabiFormu
        {
            KullaniciAdi = "60001", AdSoyad = "Test Personel", Rol = Roller.KomisyonUyesi,
            Parola = BellekKimlikUygulamasi.TestParolasi, ParolaTekrar = BellekKimlikUygulamasi.TestParolasi,
        };
        Assert.Empty(gecerli.Hatalar());

        var hatali = new YeniPersonelHesabiFormu { KullaniciAdi = "", AdSoyad = " ", Rol = Roller.SistemYoneticisi, Parola = "", ParolaTekrar = "" };
        Assert.Equal(4, hatali.Hatalar().Count); // numara, ad soyad, rol, parola

        gecerli.ParolaTekrar = "baska";
        Assert.Contains("Parolalar birbirinden farklı.", gecerli.Hatalar());

        gecerli.Parola = new string('A', PersonelHesapKurallari.ParolaEnUzun + 1);
        Assert.Contains(gecerli.Hatalar(), h => h.Contains("en fazla"));

        gecerli.ParolayiTemizle();
        Assert.Null(gecerli.Parola);
        Assert.Null(gecerli.ParolaTekrar);
    }

    // ---- Ekran modeli ----

    [Fact]
    public void RolSecenekleriYalnizcaAtanabilirRolleriKapsar()
    {
        Assert.Equal(PersonelHesapKurallari.AtanabilirRoller, PersonelHesapEkraniModeli.RolSecenekleri.Select(r => r.Deger).ToList());
        Assert.Equal(["Komisyon üyesi", "Komisyon başkanı", "Bölüm başkanı"], PersonelHesapEkraniModeli.RolSecenekleri.Select(r => r.Ad).ToList());
    }

    [Fact]
    public void KilitDurumuTurkiyeSaatiyleGosterilir_YoneticiKapatmasiAyrica()
    {
        var gecici = new PersonelHesapSatiri("a", "60010", "Geçici Kilit", [Roller.KomisyonUyesi], Simdi.AddMinutes(15), true);
        var suresiz = new PersonelHesapSatiri("b", "60011", "Süresiz Kilit", [Roller.BolumBaskani], DateTimeOffset.MaxValue, true);
        var etkin = new PersonelHesapSatiri("c", "60012", "Etkin", [Roller.KomisyonBaskani], null, false);
        var suresiDolmus = new PersonelHesapSatiri("d", "60013", "Süresi Dolmuş", [Roller.KomisyonUyesi], Simdi.AddMinutes(-1), false);

        var model = PersonelHesapEkraniModeli.Olustur([gecici, suresiz, etkin, suresiDolmus], "baska", new YeniPersonelHesabiFormu());

        Assert.Equal("Kilitli (20.12.2026 12:15 tarihine kadar)", model.Satirlar[0].DurumAdi); // UTC 09:15 = Türkiye 12:15
        Assert.True(model.Satirlar[0].Kilitli);
        Assert.False(model.Satirlar[0].Kapali);
        Assert.Equal("Kapalı", model.Satirlar[1].DurumAdi); // MaxValue = yönetici kapatması; geçici kilit tarih gösterir
        Assert.True(model.Satirlar[1].Kapali);
        Assert.Equal("Etkin", model.Satirlar[2].DurumAdi);
        Assert.Equal("Etkin", model.Satirlar[3].DurumAdi);
        Assert.False(model.Satirlar[3].Kilitli);
    }

    [Fact]
    public void YoneticiVeKendiSatiriDegistirilemezOlarakGosterilir()
    {
        var kendisi = new PersonelHesapSatiri("k1", "60020", "Ben", [Roller.SistemYoneticisi], null, false);
        var digerYonetici = new PersonelHesapSatiri("k2", "60021", "Diğer", [Roller.SistemYoneticisi], null, false);
        var personel = new PersonelHesapSatiri("k3", "60022", "Personel", [Roller.KomisyonUyesi], null, false);
        var cokRolluPersonel = new PersonelHesapSatiri("k4", "60023", "Çelişkili", [Roller.KomisyonUyesi, Roller.BolumBaskani], null, false);

        var model = PersonelHesapEkraniModeli.Olustur([kendisi, digerYonetici, personel, cokRolluPersonel], "k1", new YeniPersonelHesabiFormu());

        Assert.True(model.Satirlar[0].Kendisi);
        Assert.False(model.Satirlar[0].RoluDegistirilebilir);
        Assert.False(model.Satirlar[1].RoluDegistirilebilir);
        Assert.Equal("Sistem yöneticisi", model.Satirlar[1].RolAdi);
        Assert.True(model.Satirlar[2].RoluDegistirilebilir);
        Assert.Equal(Roller.KomisyonUyesi, model.Satirlar[2].GecerliRol);
        Assert.False(model.Satirlar[3].RoluDegistirilebilir);
        Assert.Equal("Komisyon üyesi, Bölüm başkanı", model.Satirlar[3].RolAdi);
    }

    // ---- Servis ----

    [Fact]
    public async Task ListeOgrenciHesaplariniIcermez_YoneticiyiSonraPersoneliRolSirasiylaVerir()
    {
        await uygulama.HesapOlusturAsync("100000900", Roller.Ogrenci);
        await uygulama.HesapOlusturAsync("60032", Roller.KomisyonUyesi);
        await uygulama.HesapOlusturAsync("60031", Roller.BolumBaskani);
        await uygulama.HesapOlusturAsync("60030", Roller.SistemYoneticisi);
        await uygulama.HesapOlusturAsync("60033", Roller.KomisyonBaskani);

        var liste = await ServisteAsync(s => s.ListeleAsync(Simdi));

        var adlar = liste.Select(h => h.KullaniciAdi).ToList();
        Assert.DoesNotContain("100000900", adlar);
        var sirali = liste.Where(h => h.KullaniciAdi.StartsWith("6003")).Select(h => h.KullaniciAdi).ToList();
        Assert.Equal(["60030", "60031", "60033", "60032"], sirali); // yönetici, bölüm başkanı, komisyon başkanı, üye
        Assert.All(liste, h => Assert.DoesNotContain(Roller.Ogrenci, h.Roller));
    }

    [Fact]
    public async Task KilitSuresiDoldugundaListedeKilitliGorunmez()
    {
        await uygulama.HesapOlusturAsync("60040", Roller.KomisyonUyesi);
        using (var kapsam = uygulama.Services.CreateScope())
        {
            var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
            (await kullanicilar.FindByNameAsync("60040"))!.LockoutEnd = Simdi.AddMinutes(10); // bellek deposu aynı nesneyi tutar
        }

        var kilitli = (await ServisteAsync(s => s.ListeleAsync(Simdi))).Single(h => h.KullaniciAdi == "60040");
        var sonra = (await ServisteAsync(s => s.ListeleAsync(Simdi.AddMinutes(11)))).Single(h => h.KullaniciAdi == "60040");

        Assert.True(kilitli.Kilitli);
        Assert.False(sonra.Kilitli);
    }

    [Fact]
    public async Task KendiHesabininRoluServisteDeDegistirilemez()
    {
        var hesap = await uygulama.HesapOlusturAsync("60050", Roller.KomisyonUyesi);

        // Aynı kimlikle çağrılırsa (ör. yetkisi sonradan değişen oturum) servis reddeder; rol ve denetim kaydı değişmez.
        var oncekiKayit = uygulama.Denetim.Girdiler.Count;
        var sonuc = await ServisteAsync(s => s.RolDegistirAsync("60050", Roller.BolumBaskani, Yonetici(hesap.Id)));

        Assert.False(sonuc.Basarili);
        Assert.Contains("Kendi hesabınızın rolü", string.Join(" ", sonuc.Iletiler));
        Assert.Equal(oncekiKayit, uygulama.Denetim.Girdiler.Count);
        Assert.Equal([Roller.KomisyonUyesi], uygulama.Depo.RolleriOku("60050"));
    }

    [Fact]
    public async Task KapaliHesapKomisyonBaskaniYapilamaz_MevcutBaskanKalir()
    {
        await uygulama.HesapOlusturAsync("60052", Roller.KomisyonBaskani);
        await uygulama.HesapOlusturAsync("60053", Roller.KomisyonUyesi);
        Assert.True((await ServisteAsync(s => s.KapatAsync("60053", Yonetici()))).Basarili);
        var oncekiKayit = uygulama.Denetim.Girdiler.Count;

        var sonuc = await ServisteAsync(s => s.RolDegistirAsync("60053", Roller.KomisyonBaskani, Yonetici()));

        Assert.False(sonuc.Basarili);
        Assert.Contains("Kapalı hesap komisyon başkanı yapılamaz", string.Join(" ", sonuc.Iletiler));
        Assert.Equal([Roller.KomisyonBaskani], uygulama.Depo.RolleriOku("60052"));
        Assert.Equal([Roller.KomisyonUyesi], uygulama.Depo.RolleriOku("60053"));
        Assert.Equal(oncekiKayit, uygulama.Denetim.Girdiler.Count);

        // Açılınca atama yapılabilir; kapalı hesaba diğer roller yine verilebilir (başkan düşürülmez).
        Assert.True((await ServisteAsync(s => s.RolDegistirAsync("60053", Roller.BolumBaskani, Yonetici()))).Basarili);
        Assert.Equal([Roller.KomisyonBaskani], uygulama.Depo.RolleriOku("60052"));
        Assert.True((await ServisteAsync(s => s.AcAsync("60053", Yonetici()))).Basarili);
        Assert.True((await ServisteAsync(s => s.RolDegistirAsync("60053", Roller.KomisyonBaskani, Yonetici()))).Basarili);
        Assert.Equal([Roller.KomisyonUyesi], uygulama.Depo.RolleriOku("60052"));
    }

    [Fact]
    public async Task AktorVerilmezseKonsolAktoruYazilir_VerilirseVerilenAktor()
    {
        await ServisteAsync(s => s.EkleAsync("60060", "Konsol Hesabı", Roller.KomisyonUyesi, BellekKimlikUygulamasi.TestParolasi));
        await ServisteAsync(s => s.EkleAsync("60061", "Ekran Hesabı", Roller.KomisyonUyesi, BellekKimlikUygulamasi.TestParolasi, Yonetici("yonetici-9")));

        var konsol = uygulama.Denetim.Girdiler.Single(g => g.Tur == IslemTuru.PersonelHesabiOlusturuldu && g.Aktor.Rol == "Konsol" && g.AyrintiJson.Contains(Kimlik("60060")));
        var ekran = uygulama.Denetim.Girdiler.Single(g => g.Tur == IslemTuru.PersonelHesabiOlusturuldu && g.Aktor.Id == "yonetici-9");

        Assert.Null(konsol.Aktor.Id);
        Assert.Contains(Kimlik("60061"), ekran.AyrintiJson);
        Assert.DoesNotContain(BellekKimlikUygulamasi.TestParolasi, konsol.AyrintiJson + ekran.AyrintiJson);
    }

    // ---- Kapatma / açma ----

    [Fact]
    public async Task KapatmaSuresizKilitKoyarDamgayiYenilerVeDenetimeYazar_AcmaKilidiVeSayaciSifirlar()
    {
        var hesap = await uygulama.HesapOlusturAsync("60100", Roller.KomisyonBaskani);
        var damga = hesap.SecurityStamp;
        var yonetici = Yonetici("yonetici-kapat");

        var kapatma = await ServisteAsync(s => s.KapatAsync("60100", yonetici));

        Assert.True(kapatma.Basarili);
        Assert.True(hesap.LockoutEnabled); // bellek deposu aynı nesneyi tutar
        Assert.Equal(DateTimeOffset.MaxValue, hesap.LockoutEnd);
        Assert.NotEqual(damga, hesap.SecurityStamp);
        var satir = (await ServisteAsync(s => s.ListeleAsync(DateTimeOffset.UtcNow))).Single(h => h.KullaniciAdi == "60100");
        Assert.True(satir.Kilitli);
        Assert.True(satir.Kapali);
        var kayit = Assert.Single(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.PersonelHesabiKapatildi && g.AyrintiJson.Contains(hesap.Id));
        Assert.Equal("yonetici-kapat", kayit.Aktor.Id);

        hesap.AccessFailedCount = 3;
        var acma = await ServisteAsync(s => s.AcAsync("60100", yonetici));

        Assert.True(acma.Basarili);
        Assert.Null(hesap.LockoutEnd);
        Assert.Equal(0, hesap.AccessFailedCount);
        Assert.Single(uygulama.Denetim.Girdiler, g => g.Tur == IslemTuru.PersonelHesabiAcildi && g.AyrintiJson.Contains(hesap.Id));
        Assert.False((await ServisteAsync(s => s.ListeleAsync(DateTimeOffset.UtcNow))).Single(h => h.KullaniciAdi == "60100").Kilitli);
    }

    [Fact]
    public async Task ZatenKapaliVeZatenAcikHesapDegismezVeDenetimeYazilmaz()
    {
        var hesap = await uygulama.HesapOlusturAsync("60101", Roller.KomisyonUyesi);

        var acik = await ServisteAsync(s => s.AcAsync("60101", Yonetici()));
        Assert.False(acik.Basarili);
        Assert.Contains("zaten açık", string.Join(" ", acik.Iletiler));

        await ServisteAsync(s => s.KapatAsync("60101", Yonetici()));
        var damga = hesap.SecurityStamp;
        var kayitSayisi = uygulama.Denetim.Girdiler.Count;
        var kapali = await ServisteAsync(s => s.KapatAsync("60101", Yonetici()));

        Assert.False(kapali.Basarili);
        Assert.Contains("zaten kapalı", string.Join(" ", kapali.Iletiler));
        Assert.Equal(damga, hesap.SecurityStamp);
        Assert.Equal(kayitSayisi, uygulama.Denetim.Girdiler.Count);
    }

    [Fact]
    public async Task GeciciKilitliHesapKapatilabilirVeKilidiKaldirilabilir()
    {
        var kilitli = await uygulama.HesapOlusturAsync("60102", Roller.KomisyonUyesi);
        kilitli.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);
        var kapatilacak = await uygulama.HesapOlusturAsync("60103", Roller.KomisyonUyesi);
        kapatilacak.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);

        Assert.True((await ServisteAsync(s => s.AcAsync("60102", Yonetici()))).Basarili);
        Assert.True((await ServisteAsync(s => s.KapatAsync("60103", Yonetici()))).Basarili);

        Assert.Null(kilitli.LockoutEnd);
        Assert.Equal(DateTimeOffset.MaxValue, kapatilacak.LockoutEnd);
        Assert.Contains("geciciKilit", uygulama.Denetim.Girdiler.Single(g => g.Tur == IslemTuru.PersonelHesabiAcildi && g.AyrintiJson.Contains(kilitli.Id)).AyrintiJson);
        Assert.Contains("geciciKilit", uygulama.Denetim.Girdiler.Single(g => g.Tur == IslemTuru.PersonelHesabiKapatildi && g.AyrintiJson.Contains(kapatilacak.Id)).AyrintiJson);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KendiOgrenciYoneticiVeOlmayanHesapKapatilipAcilamaz(bool kapatma)
    {
        var onek = kapatma ? "6007" : "6008";
        var kendi = await uygulama.HesapOlusturAsync($"{onek}0", Roller.KomisyonUyesi);
        var ogrenci = await uygulama.HesapOlusturAsync($"1000{onek}1", Roller.Ogrenci);
        var yoneticiHesabi = await uygulama.HesapOlusturAsync($"{onek}2", Roller.SistemYoneticisi);
        var cokRollu = await uygulama.HesapOlusturAsync($"{onek}3", Roller.KomisyonUyesi);
        using (var kapsam = uygulama.Services.CreateScope())
        {
            Assert.True((await kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>().AddToRoleAsync(cokRollu, Roller.BolumBaskani)).Succeeded);
        }
        var kayitSayisi = uygulama.Denetim.Girdiler.Count;

        Task<HesapSonucu> Calistir(string no, DenetimAktoru aktor) =>
            ServisteAsync(s => kapatma ? s.KapatAsync(no, aktor) : s.AcAsync(no, aktor));

        var kendisi = await Calistir($"{onek}0", Yonetici(kendi.Id));
        Assert.Contains("Kendi hesabınız", string.Join(" ", kendisi.Iletiler));
        foreach (var no in new[] { $"1000{onek}1", $"{onek}2", $"{onek}3", "59997", "", "  " })
        {
            var sonuc = await Calistir(no, Yonetici());
            Assert.False(sonuc.Basarili);
        }

        Assert.False(kendisi.Basarili);
        Assert.All(new[] { kendi, ogrenci, yoneticiHesabi, cokRollu }, k => Assert.Null(k.LockoutEnd));
        Assert.Equal(kayitSayisi, uygulama.Denetim.Girdiler.Count);
    }

    [Fact]
    public void DurumDugmesiYalnizcaPersonelSatirindaVeKendisindeDegil()
    {
        var kendisi = new PersonelHesapSatiri("k1", "60090", "Ben", [Roller.SistemYoneticisi], null, false);
        var personel = new PersonelHesapSatiri("k2", "60091", "Personel", [Roller.KomisyonUyesi], null, false);
        var model = PersonelHesapEkraniModeli.Olustur([kendisi, personel], "k1", new YeniPersonelHesabiFormu());

        Assert.False(model.Satirlar[0].DurumuDegistirilebilir);
        Assert.True(model.Satirlar[1].DurumuDegistirilebilir);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("2026-12-20T09:15:00+00:00", false)] // geçici kilit
    [InlineData("9999-12-31T23:59:59.9999999+00:00", true)] // DateTimeOffset.MaxValue
    public void KapaliMiYalnizcaSuresizKilittiTanir(string? bitis, bool beklenen)
    {
        DateTimeOffset? deger = bitis is null ? null : DateTimeOffset.Parse(bitis, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(beklenen, PersonelHesapKurallari.KapaliMi(deger));
        Assert.True(PersonelHesapKurallari.KapaliMi(DateTimeOffset.MaxValue));
    }

    private string Kimlik(string no) => uygulama.Depo.KimlikBul(no)!;
}
