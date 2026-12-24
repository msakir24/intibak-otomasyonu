using System.Net.Mail;
using System.Threading.Channels;
using Intibak.Web.Services.Hesap;
using Microsoft.Extensions.Logging.Abstractions;

namespace Intibak.Tests.Yetkilendirme;

// Hesap e-postalarının arka plan kuyruğu ve aynı adrese bekleme süresi; SMTP ve veritabanı yoktur.
public class KuyrukluHesapPostasiTestleri
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private static readonly Uri Baglanti = new("https://intibak.example.test/sentetik");

    private sealed class Saat : TimeProvider
    {
        public DateTimeOffset An { get; set; } = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => An;
    }

    private sealed class Gonderici : IHesapPostasi
    {
        private readonly Channel<(string Alici, HesapPostaTuru Tur)> _gelen = Channel.CreateUnbounded<(string, HesapPostaTuru)>();

        /// <summary>Tamamlanana kadar gönderim bitmez (yavaş SMTP).</summary>
        public Task Engel { get; init; } = Task.CompletedTask;
        public bool Hazir => true;

        public async Task GonderAsync(string alici, Uri baglanti, HesapPostaTuru tur)
        {
            await Engel;
            _gelen.Writer.TryWrite((alici, tur));
            if (alici.StartsWith("hata", StringComparison.Ordinal)) throw new SmtpException("sentetik");
        }

        public async Task<(string Alici, HesapPostaTuru Tur)> SiradakiAsync() =>
            await _gelen.Reader.ReadAsync(Iptal).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Iptal);
    }

    private static async Task<KuyrukluHesapPostasi> BaslatAsync(Gonderici gonderici, Saat saat)
    {
        var kuyruk = new KuyrukluHesapPostasi(gonderici, saat, NullLogger<KuyrukluHesapPostasi>.Instance);
        await kuyruk.StartAsync(Iptal);
        return kuyruk;
    }

    [Fact]
    public async Task GonderimBeklenmeden_Doner_IletiArkaPlandaGider()
    {
        var engel = new TaskCompletionSource();
        var gonderici = new Gonderici { Engel = engel.Task };
        using var kuyruk = await BaslatAsync(gonderici, new Saat());

        var cagri = kuyruk.GonderAsync("a@example.test", Baglanti, HesapPostaTuru.ParolaYenileme);

        Assert.True(cagri.IsCompletedSuccessfully); // SMTP henüz bitmedi
        engel.SetResult();
        Assert.Equal(("a@example.test", HesapPostaTuru.ParolaYenileme), await gonderici.SiradakiAsync());
        await kuyruk.StopAsync(Iptal);
    }

    [Fact]
    public async Task AyniAdreseBeklemeSuresiDolmadanTekrarGonderilmez()
    {
        var gonderici = new Gonderici();
        var saat = new Saat();
        using var kuyruk = await BaslatAsync(gonderici, saat);
        Task Gonder(string alici, HesapPostaTuru tur = HesapPostaTuru.ParolaYenileme) => kuyruk.GonderAsync(alici, Baglanti, tur);

        await Gonder("a@example.test");
        saat.An += KuyrukluHesapPostasi.Bekleme - TimeSpan.FromSeconds(1);
        await Gonder("A@Example.Test "); // aynı adres: atlanır
        await Gonder("b@example.test");  // başka adres: gider
        await Gonder("a@example.test", HesapPostaTuru.OgrenciKaydi); // başka tür: gider
        saat.An += TimeSpan.FromSeconds(1);
        await Gonder("a@example.test"); // süre doldu

        Assert.Equal(("a@example.test", HesapPostaTuru.ParolaYenileme), await gonderici.SiradakiAsync());
        Assert.Equal(("b@example.test", HesapPostaTuru.ParolaYenileme), await gonderici.SiradakiAsync());
        Assert.Equal(("a@example.test", HesapPostaTuru.OgrenciKaydi), await gonderici.SiradakiAsync());
        Assert.Equal(("a@example.test", HesapPostaTuru.ParolaYenileme), await gonderici.SiradakiAsync());
        await kuyruk.StopAsync(Iptal);
    }

    [Fact]
    public async Task GonderimHatasiKuyruguDurdurmaz()
    {
        var gonderici = new Gonderici();
        using var kuyruk = await BaslatAsync(gonderici, new Saat());

        await kuyruk.GonderAsync("hata@example.test", Baglanti, HesapPostaTuru.OgrenciKaydi);
        await kuyruk.GonderAsync("sonraki@example.test", Baglanti, HesapPostaTuru.OgrenciKaydi);

        Assert.Equal("hata@example.test", (await gonderici.SiradakiAsync()).Alici);
        Assert.Equal("sonraki@example.test", (await gonderici.SiradakiAsync()).Alici);
        await kuyruk.StopAsync(Iptal);
    }
}
