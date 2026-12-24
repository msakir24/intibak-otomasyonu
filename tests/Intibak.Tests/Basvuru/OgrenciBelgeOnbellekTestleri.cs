using System.Reflection;
using Intibak.Web.Areas.Ogrenci.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Tests.Basvuru;

public class OgrenciBelgeOnbellekTestleri
{
    [Fact]
    public void BelgeIndirmeEylemiTarayiciVeVekilOnbelleginiEngeller()
    {
        var eylem = typeof(BasvurularimController).GetMethod(nameof(BasvurularimController.Belge));
        Assert.NotNull(eylem);

        var onbellek = eylem.GetCustomAttribute<ResponseCacheAttribute>();
        Assert.NotNull(onbellek);
        Assert.True(onbellek.NoStore);
        Assert.Equal(ResponseCacheLocation.None, onbellek.Location);
    }
}
