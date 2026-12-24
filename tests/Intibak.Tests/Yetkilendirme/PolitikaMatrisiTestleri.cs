using System.Reflection;
using System.Security.Claims;
using Intibak.Web.Domain;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.Yetkilendirme;

/// <summary>
/// Her politika için her rolün sonucu açıkça yazılı (tam matris). Yeni bir politika veya rol eklenirse
/// <see cref="MatrisTumPolitikalariKapsar"/> ve <see cref="MatrisTumRolleriKapsar"/> testleri matrisin güncellenmesini zorlar.
/// </summary>
public class PolitikaMatrisiTestleri
{
    private static readonly string[] TumRoller =
        [Roller.Ogrenci, Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani, Roller.SistemYoneticisi];

    // Politika → o politikaya GİREBİLEN roller. Listede olmayan her rol reddedilmelidir.
    private static readonly Dictionary<string, string[]> Izinli = new()
    {
        [Politikalar.Ogrenci] = [Roller.Ogrenci],
        [Politikalar.BolumPaneli] = [Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani],
        [Politikalar.BasvuruGoruntuleme] = [Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani],
        [Politikalar.Komisyon] = [Roller.KomisyonUyesi, Roller.KomisyonBaskani],
        [Politikalar.KuralAyarlari] = [Roller.KomisyonBaskani],
        [Politikalar.BelgeAyarlari] = [Roller.KomisyonBaskani, Roller.BolumBaskani],
        [Politikalar.MufredatYonetimi] = [Roller.BolumBaskani],
        [Politikalar.SistemYonetimi] = [Roller.SistemYoneticisi],
        [Politikalar.PersonelHesabi] = [Roller.KomisyonUyesi, Roller.KomisyonBaskani, Roller.BolumBaskani, Roller.SistemYoneticisi],
    };

    private static readonly IAuthorizationService Yetki = YetkiServisi();

    private static IAuthorizationService YetkiServisi()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationBuilder().PolitikalariEkle();
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal Kullanici(params string[] roller) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "kullanici-1"), .. roller.Select(r => new Claim(ClaimTypes.Role, r))],
            authenticationType: "Test"));

    public static TheoryData<string, string, bool> Tam()
    {
        var veri = new TheoryData<string, string, bool>();
        foreach (var (politika, izinli) in Izinli)
            foreach (var rol in TumRoller)
                veri.Add(politika, rol, izinli.Contains(rol));
        return veri;
    }

    [Theory]
    [MemberData(nameof(Tam))]
    public async Task RolPolitikaSonucuBeklenenGibidir(string politika, string rol, bool beklenen)
    {
        var sonuc = await Yetki.AuthorizeAsync(Kullanici(rol), null, politika);

        Assert.Equal(beklenen, sonuc.Succeeded);
    }

    [Theory]
    [MemberData(nameof(PolitikaAdlari))]
    public async Task OturumsuzKullaniciHicbirPolitikayaGiremez(string politika)
    {
        var sonuc = await Yetki.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null, politika);

        Assert.False(sonuc.Succeeded);
    }

    [Theory]
    [MemberData(nameof(PolitikaAdlari))]
    public async Task RolsuzOturumluKullaniciHicbirPolitikayaGiremez(string politika)
    {
        var sonuc = await Yetki.AuthorizeAsync(Kullanici(), null, politika);

        Assert.False(sonuc.Succeeded);
    }

    public static TheoryData<string> PolitikaAdlari()
    {
        var veri = new TheoryData<string>();
        foreach (var ad in Izinli.Keys) veri.Add(ad);
        return veri;
    }

    [Fact]
    public void MatrisTumPolitikalariKapsar()
    {
        var tanimli = typeof(Politikalar).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .Order().ToArray();

        Assert.Equal(tanimli, Izinli.Keys.Order().ToArray());
    }

    [Fact]
    public void MatrisTumRolleriKapsar()
    {
        var tanimli = typeof(Roller).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .Order().ToArray();

        Assert.Equal(tanimli, TumRoller.Order().ToArray());
    }
}
