using Intibak.Web.Areas.Bolum.Controllers;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Intibak.Tests.Komisyon;

public sealed class KuralAyarlariEkraniTestleri
{
    [Fact]
    public void EkranYalnizcaKuralAyarlariPolitikasiniIster()
    {
        Assert.Equal(Politikalar.BolumPaneli,
            Attribute.GetCustomAttribute(typeof(KuralAyarlariController), typeof(AuthorizeAttribute)) is AuthorizeAttribute yetki
                ? yetki.Policy : null);
        Assert.Single(typeof(KuralAyarlariController).GetMethods(System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly));
        Assert.Equal(Politikalar.KuralAyarlari, typeof(KuralAyarlariController).GetMethod(nameof(KuralAyarlariController.Index))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>().Single().Policy);
    }

    [Fact]
    public void GorunumHesaptaKullanilanSabitDegeriGosterir()
    {
        var gorunum = Assert.IsType<ViewResult>(new KuralAyarlariController().Index());
        Assert.Equal(IntibakKurallari.AktsToleransi, Assert.IsType<KuralAyarlariGorunumu>(gorunum.Model).AktsToleransi);
    }
}
