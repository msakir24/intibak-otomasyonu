namespace Intibak.Web.Services.MufredatAktarimi;

public enum BildirimDuzeyi
{
    /// <summary>Aktarımı engeller; tek bir hata varsa veritabanına hiçbir şey yazılmaz.</summary>
    Hata,

    /// <summary>Kullanıcıya gösterilir ama aktarımı engellemez (ör. tanınmayan sütun).</summary>
    Uyari
}

/// <summary>
/// Doğrulamanın bulduğu bir sorun. Satır, Excel'de görünen satır numarasıdır; sayfa veya sütun düzeyindeki
/// bildirimlerde satır ya da sütun boş kalır.
/// </summary>
public sealed record AktarimBildirimi(BildirimDuzeyi Duzey, string Sayfa, int? Satir, string? Sutun, string Mesaj);

/// <summary>
/// Doğrulama boyunca hataları ve uyarıları toplar. Doğrulama ilk hatada durmaz; kullanıcı bütün sorunları birlikte görür.
/// </summary>
public sealed class AktarimBildirimleri
{
    private readonly List<AktarimBildirimi> _tumu = [];

    public IReadOnlyList<AktarimBildirimi> Tumu => _tumu;
    public IEnumerable<AktarimBildirimi> Hatalar => _tumu.Where(b => b.Duzey == BildirimDuzeyi.Hata);
    public IEnumerable<AktarimBildirimi> Uyarilar => _tumu.Where(b => b.Duzey == BildirimDuzeyi.Uyari);
    public bool HataVarMi => _tumu.Any(b => b.Duzey == BildirimDuzeyi.Hata);

    public void HataEkle(string sayfa, int? satir, string? sutun, string mesaj) =>
        Ekle(BildirimDuzeyi.Hata, sayfa, satir, sutun, mesaj);

    public void UyariEkle(string sayfa, int? satir, string? sutun, string mesaj) =>
        Ekle(BildirimDuzeyi.Uyari, sayfa, satir, sutun, mesaj);

    private void Ekle(BildirimDuzeyi duzey, string sayfa, int? satir, string? sutun, string mesaj)
    {
        ArgumentNullException.ThrowIfNull(sayfa);
        ArgumentException.ThrowIfNullOrWhiteSpace(mesaj);
        _tumu.Add(new AktarimBildirimi(duzey, sayfa, satir, sutun, mesaj));
    }
}
