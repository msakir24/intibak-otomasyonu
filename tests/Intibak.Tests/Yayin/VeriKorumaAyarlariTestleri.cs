using Intibak.Web.Services.Yayin;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Yayin;

/// <summary>Data Protection anahtarlarının kalıcı saklanması (AŞ8). Yalnızca geçici klasör kullanır; veritabanına gitmez.</summary>
public class VeriKorumaAyarlariTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "intibak-dp-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_klasor)) Directory.Delete(_klasor, recursive: true);
    }

    private static IConfiguration Ayarlar(string? klasor) =>
        VekilAyarlariTestleri.Ayarlar((VeriKorumaAyarlari.AnahtarKlasoruAnahtari, klasor));

    private static ServiceProvider SaglayiciOlustur(IConfiguration ayarlar)
    {
        var servisler = new ServiceCollection().AddLogging();
        servisler.AddIntibakVeriKoruma(ayarlar);
        return servisler.BuildServiceProvider();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void KlasorTanimsizsaVarsayilanDavranisKorunurVeServisEklenmez(string? klasor)
    {
        var servisler = new ServiceCollection();

        servisler.AddIntibakVeriKoruma(Ayarlar(klasor));

        Assert.Empty(servisler);
    }

    [Theory]
    [InlineData("anahtarlar")]
    [InlineData("..\\anahtarlar")]
    public void BagilYolReddedilir(string klasor)
    {
        var hata = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddIntibakVeriKoruma(Ayarlar(klasor)));
        Assert.Contains(VeriKorumaAyarlari.AnahtarKlasoruAnahtari, hata.Message);
    }

    [Fact]
    public void AnahtarlarYapilandirilanKlasoreYazilirVeYenidenBaslatmadaOkunur()
    {
        string korunmus;
        using (var ilk = SaglayiciOlustur(Ayarlar(_klasor)))
        {
            korunmus = ilk.GetRequiredService<IDataProtectionProvider>().CreateProtector("Intibak.Test").Protect("sentetik-veri");
        }

        Assert.NotEmpty(Directory.GetFiles(_klasor, "key-*.xml"));

        // Yeni bir süreç gibi: yeni sağlayıcı aynı klasörden aynı anahtarı okur.
        using var ikinci = SaglayiciOlustur(Ayarlar(_klasor));
        Assert.Equal("sentetik-veri", ikinci.GetRequiredService<IDataProtectionProvider>().CreateProtector("Intibak.Test").Unprotect(korunmus));
    }

    [Fact]
    public void FarkliKlasordekiAnahtarlaBaskasininVerisiCozulemez()
    {
        string korunmus;
        using (var ilk = SaglayiciOlustur(Ayarlar(_klasor)))
            korunmus = ilk.GetRequiredService<IDataProtectionProvider>().CreateProtector("Intibak.Test").Protect("sentetik-veri");

        var baskaKlasor = _klasor + "-baska";
        try
        {
            using var baska = SaglayiciOlustur(Ayarlar(baskaKlasor));
            Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() =>
                baska.GetRequiredService<IDataProtectionProvider>().CreateProtector("Intibak.Test").Unprotect(korunmus));
        }
        finally
        {
            if (Directory.Exists(baskaKlasor)) Directory.Delete(baskaKlasor, recursive: true);
        }
    }
}
