using System.Collections.Concurrent;
using Intibak.Web.Services.YapayZeka;

namespace Intibak.Tests.YapayZeka;

/// <summary>
/// Sözcük sayımına dayanan, belirlenimci sahte gömücü: ortak sözcüğü çok olan metinler yakın çıkar. Çağrıları ve
/// aynı anda süren çağrı sayısını kaydeder.
/// </summary>
public sealed class SahteMetinGomucu : IMetinGomucu
{
    private readonly Dictionary<string, int> _sozluk = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _cagrilar = new();
    private int _suren;

    public bool Kullanilamaz { get; init; }

    public TimeSpan Gecikme { get; init; }

    public int EnFazlaEszamanli { get; private set; }

    public int ToplamCagri => _cagrilar.Values.Sum();

    public int Sayi(string metin) => _cagrilar.GetValueOrDefault(metin);

    public float[]? Gom(string metin)
    {
        var suren = Interlocked.Increment(ref _suren);
        try
        {
            lock (_sozluk) EnFazlaEszamanli = Math.Max(EnFazlaEszamanli, suren);
            _cagrilar.AddOrUpdate(metin, 1, (_, n) => n + 1);
            if (Gecikme > TimeSpan.Zero) Thread.Sleep(Gecikme);
            if (Kullanilamaz) return null;

            var vektor = new float[512];
            lock (_sozluk)
            {
                foreach (var sozcuk in metin.Split([' ', ',', ';', ':', '.', '\n'], StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!_sozluk.TryGetValue(sozcuk, out var i)) _sozluk[sozcuk] = i = _sozluk.Count;
                    vektor[i % vektor.Length]++;
                }
            }
            var boy = MathF.Sqrt(vektor.Sum(x => x * x));
            if (boy > 0) for (var d = 0; d < vektor.Length; d++) vektor[d] /= boy;
            return vektor;
        }
        finally
        {
            Interlocked.Decrement(ref _suren);
        }
    }
}
