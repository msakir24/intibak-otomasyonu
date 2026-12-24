using Intibak.Web.Domain;
using Microsoft.Extensions.Options;

namespace Intibak.Web.Services.Panel;

public enum BasvuruSureDurumu
{
    DevamEdiyor,
    Yaklasiyor,
    Gecikti,
    TakvimEksik,
    GelisTarihiBelirsiz,
}

public sealed record BasvuruSuresi(DateOnly? SonGun, BasvuruSureDurumu Durum, int? KalanIsGunu = null);

public sealed class IsGunuTakvimiAyarlari
{
    public Dictionary<int, DateOnly[]> YillikTatilTarihleri { get; set; } = [];
    public DateOnly[] EkTatilTarihleri { get; set; } = [];
}

/// <summary>İstek boyunca aynı Türkiye tarihini kullanarak komisyonun karar hazırlama süresini hesaplar.</summary>
public sealed class BasvuruSureTakibi(TimeProvider zaman, IOptions<IsGunuTakvimiAyarlari> takvim)
{
    private static readonly TimeZoneInfo Turkiye = TurkiyeZamani.Dilimi;
    private readonly Dictionary<int, HashSet<DateOnly>> yillikTatiller = takvim.Value.YillikTatilTarihleri
        .ToDictionary(yil => yil.Key, yil => yil.Value.ToHashSet());
    private readonly HashSet<DateOnly> ekTatiller = takvim.Value.EkTatilTarihleri.ToHashSet();

    public DateOnly Bugun { get; } = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(zaman.GetUtcNow(), Turkiye).DateTime);

    public BasvuruSuresi? Hesapla(BasvuruDurumu durum, DateOnly? yaziTarihi, DateTime? gonderilmeZamani)
    {
        if (durum is not (BasvuruDurumu.Yeni or BasvuruDurumu.Inceleniyor)) return null;
        var gelis = yaziTarihi ?? GonderimTarihi(gonderilmeZamani);
        if (gelis is not { } tarih || tarih > Bugun) return new(null, BasvuruSureDurumu.GelisTarihiBelirsiz);

        var gun = 0;
        var kalan = 0;
        while (gun < 5)
        {
            if (tarih == DateOnly.MaxValue) return new(null, BasvuruSureDurumu.TakvimEksik);
            tarih = tarih.AddDays(1);
            if (tarih.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || SabitTatilMi(tarih)) continue;
            if (!yillikTatiller.TryGetValue(tarih.Year, out var tatiller))
                return new(null, BasvuruSureDurumu.TakvimEksik);
            if (tatiller.Contains(tarih) || ekTatiller.Contains(tarih)) continue;
            gun++;
            if (tarih > Bugun) kalan++;
        }

        var sureDurumu = Bugun > tarih ? BasvuruSureDurumu.Gecikti
            : kalan <= 2 ? BasvuruSureDurumu.Yaklasiyor
            : BasvuruSureDurumu.DevamEdiyor;
        return new(tarih, sureDurumu, kalan);
    }

    private static DateOnly? GonderimTarihi(DateTime? gonderim)
    {
        if (gonderim is not { } an) return null;
        // Gönderim UTC saklanır. SQL Server datetime2 alanı DateTime.Kind bilgisini saklamaz.
        var utc = an.Kind == DateTimeKind.Local ? an.ToUniversalTime() : DateTime.SpecifyKind(an, DateTimeKind.Utc);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, Turkiye));
    }

    // 28 Ekim öğleden sonra tatil. Takvim gününü tam gün dışarıda bırakırız.
    private static bool SabitTatilMi(DateOnly tarih) =>
        (tarih.Month, tarih.Day) is (1, 1) or (4, 23) or (5, 1) or (5, 19) or (7, 15) or (8, 30) or (10, 28) or (10, 29);
}
