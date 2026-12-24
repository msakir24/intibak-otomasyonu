namespace Intibak.Web.Services.Hesap;

public sealed record DemoPosta(string Alici, Uri Baglanti, HesapPostaTuru Tur);

public sealed class DemoPostaKutusu : IHesapPostasi
{
    private const int Kapasite = 30;
    private readonly Queue<DemoPosta> _iletiler = new();

    public bool Hazir => true;

    public Task GonderAsync(string alici, Uri baglanti, HesapPostaTuru tur)
    {
        lock (_iletiler)
        {
            if (_iletiler.Count == Kapasite) _iletiler.Dequeue();
            _iletiler.Enqueue(new(alici, baglanti, tur));
        }
        return Task.CompletedTask;
    }

    public IReadOnlyList<DemoPosta> Liste()
    {
        lock (_iletiler) return _iletiler.Reverse().ToArray();
    }
}
