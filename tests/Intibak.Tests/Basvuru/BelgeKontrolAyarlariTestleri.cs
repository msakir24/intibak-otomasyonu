using System.Reflection;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Microsoft.Extensions.Configuration;

namespace Intibak.Tests.Basvuru;

public sealed class BelgeKontrolAyarlariTestleri
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("false", false)]
    [InlineData("1", false)]
    [InlineData("geçersiz", false)]
    [InlineData("true", true)]
    public void YalnizcaGecerliTrueBayragiEtkinlestirir(string? deger, bool beklenen)
    {
        var ayarlar = Ayarlar(deger);
        Assert.Equal(beklenen, BelgeKontrolAyarlari.EtkinMi(ayarlar));
        Assert.False(BelgeKontrolAyarlari.EtkinMi(ayarlar, new KapaliBelgeKontrolu()));
    }

    [Theory]
    [InlineData(BelgeTuru.Transkript)]
    [InlineData(BelgeTuru.DersIcerigi)]
    [InlineData(BelgeTuru.OnayliTurkceIcerik)]
    [InlineData(BelgeTuru.Dilekce)]
    public async Task KapaliKontrolIcerigeErismez(BelgeTuru tur)
    {
        // Kapalı bir akışa herhangi bir erişim istisna üretir.
        using var akis = new MemoryStream("sentetik"u8.ToArray());
        akis.Dispose();
        var sonuc = await new KapaliBelgeKontrolu().KontrolEtAsync(tur, akis, TestContext.Current.CancellationToken);
        Assert.Equal(BelgeKontrolDurumu.KontrolEdilmedi, sonuc.Durum);
    }

    [Fact]
    public void KapaliKontrolVeritabaniVeyaDisServisBagimliligiTasimaz()
    {
        var tur = typeof(KapaliBelgeKontrolu);
        var kurucu = Assert.Single(tur.GetConstructors());
        Assert.Empty(kurucu.GetParameters());
        Assert.Empty(tur.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic));

        var sozlesme = Assert.Single(typeof(IBelgeKontrolu).GetMethods());
        Assert.Equal(typeof(Task<(BelgeKontrolDurumu, string?)>), sozlesme.ReturnType);
        Assert.Equal(new[] { typeof(BelgeTuru), typeof(Stream), typeof(CancellationToken), typeof(string) },
            sozlesme.GetParameters().Select(p => p.ParameterType));
    }

    private static IConfiguration Ayarlar(string? deger) => new ConfigurationBuilder()
        .AddInMemoryCollection(deger is null ? [] : new Dictionary<string, string?> { [BelgeKontrolAyarlari.EtkinlikAnahtari] = deger })
        .Build();
}
