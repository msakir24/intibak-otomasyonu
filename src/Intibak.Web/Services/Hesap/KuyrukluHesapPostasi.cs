using System.Threading.Channels;

namespace Intibak.Web.Services.Hesap;

/// <summary>
/// Hesap e-postalarını (kayıt doğrulama, şifre yenileme) istekten ayırır: <see cref="GonderAsync"/> iletiyi bellek içi
/// kuyruğa koyup hemen döner, gönderim arka planda yapılır; böylece yanıt süresi adresin kayıtlı olup olmadığını
/// göstermez. Aynı adrese aynı türde ileti <see cref="Bekleme"/> dolmadan yeniden kuyruğa alınmaz. Çağırana hiçbir
/// durumda fark bildirilmez. Kuyruk ve bekleme süreleri bellektedir: uygulama yeniden başlarsa bekleyen iletiler düşer
/// (kullanıcı yeniden ister). Adres, bağlantı ve sunucu hata metni günlüğe yazılmaz.
/// </summary>
public sealed class KuyrukluHesapPostasi(IHesapPostasi gonderici, TimeProvider zaman, ILogger<KuyrukluHesapPostasi> gunluk)
    : BackgroundService, IHesapPostasi
{
    public static readonly TimeSpan Bekleme = TimeSpan.FromMinutes(2);
    public const int KuyrukSiniri = 200;

    private sealed record Ileti(string Alici, Uri Baglanti, HesapPostaTuru Tur);

    private readonly Channel<Ileti> _kuyruk = Channel.CreateBounded<Ileti>(KuyrukSiniri);
    private readonly Dictionary<(HesapPostaTuru, string), DateTimeOffset> _sonGonderimler = new();
    private readonly object _kilit = new();

    public bool Hazir => gonderici.Hazir;

    public Task GonderAsync(string alici, Uri baglanti, HesapPostaTuru tur)
    {
        var anahtar = (tur, alici.Trim().ToLowerInvariant());
        lock (_kilit)
        {
            var simdi = zaman.GetUtcNow();
            // Süresi dolan kayıtlar atılır; sözlük yalnızca son iki dakikanın adreslerini tutar.
            foreach (var eski in _sonGonderimler.Where(k => simdi - k.Value >= Bekleme).Select(k => k.Key).ToList())
                _sonGonderimler.Remove(eski);

            if (_sonGonderimler.ContainsKey(anahtar)) return Task.CompletedTask;
            if (_kuyruk.Writer.TryWrite(new Ileti(alici, baglanti, tur))) _sonGonderimler[anahtar] = simdi;
            else gunluk.LogWarning("Hesap e-postası kuyruğu dolu; ileti gönderilmeyecek.");
        }
        return Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var ileti in _kuyruk.Reader.ReadAllAsync(stoppingToken))
        {
            try { await gonderici.GonderAsync(ileti.Alici, ileti.Baglanti, ileti.Tur); }
            // Burada yakalanmayan bir hata arka plan hizmetini (ve uygulamayı) durdurur; bu yüzden her hata yakalanır.
            catch (Exception hata)
            {
                gunluk.LogWarning("{Tur} e-postası gönderilemedi ({HataTuru}).", ileti.Tur, hata.GetType().Name);
            }
        }
    }
}
