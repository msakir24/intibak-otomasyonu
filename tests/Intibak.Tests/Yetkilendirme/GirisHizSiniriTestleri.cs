using System.Net;

namespace Intibak.Tests.Yetkilendirme;

public sealed class GirisHizSiniriTestleri
{
    [Fact]
    public async Task AyniBaglantidanOtuzBirinciGirisIstegi429Doner()
    {
        using var uygulama = new BellekKimlikUygulamasi();
        using var istemci = uygulama.CerezliIstemci();
        var iptal = TestContext.Current.CancellationToken;

        for (var i = 0; i < 30; i++)
        {
            using var yanit = await BellekKimlikUygulamasi.GirisYapAsync(
                istemci, "985000001", "Sentetik-yanlis-parola");
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        }

        using var sinirYaniti = await BellekKimlikUygulamasi.GirisYapAsync(
            istemci, "985000002", "Sentetik-yanlis-parola");
        Assert.Equal(HttpStatusCode.TooManyRequests, sinirYaniti.StatusCode);
        Assert.True(sinirYaniti.Headers.CacheControl?.NoStore);

        using var formYaniti = await istemci.GetAsync("/Hesap/Giris", iptal);
        Assert.Equal(HttpStatusCode.OK, formYaniti.StatusCode);
    }
}
