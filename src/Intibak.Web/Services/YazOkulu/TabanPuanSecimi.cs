using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>Etkin bir ÖSYM tablosundaki program satırı; puan seçiminin veritabanından bağımsız girdisi.</summary>
public sealed record OsymSatiri(int TabloId, short Yil, string ProgramKodu, string UniversiteAdi, string? BirimAdi, string ProgramAdi,
    OsymUniversiteTuru UniversiteTuru, OsymPuanTuru PuanTuru, OsymOgretimTuru OgretimTuru, OsymBursDurumu? BursDurumu, decimal? EnKucukPuan);

public sealed record SecilenPuan(decimal? Puan, short? KaynakYil, int? TabloId, TabanPuanKaynagi Kaynak)
{
    public static SecilenPuan Yok { get; } = new(null, null, null, TabanPuanKaynagi.Yok);
}

/// <summary>
/// Karşılaştırmada kullanılacak taban puanların seçimi (Yönerge Md. 26). Girdi yalnızca yüklü ve etkin tabloların
/// satırlarıdır; yüklenmemiş yılın puanı bu yüzden hiçbir koşulda dönemez (kabul testi 8). Hangi satırın esas olduğu
/// belirlenemiyorsa tahmin edilmez, puan boş döner.
/// </summary>
public static class TabanPuanSecimi
{
    /// <summary>DGS ile gelende DGS (kullanıcı kararı K-01); diğer bütün giriş türlerinde YKS (Karar Y-2, geçici).</summary>
    public static OsymSinavi Sinav(GirisTuru girisTuru) => girisTuru == GirisTuru.DikeyGecis ? OsymSinavi.Dgs : OsymSinavi.Yks;

    /// <summary>Öğrencinin kendi programının puanı: yalnızca yerleştiği yılın normal öğretim satırı. Başka yıla bakılmaz.</summary>
    public static SecilenPuan KendiPuan(short yil, string? programKodu, IReadOnlyCollection<OsymSatiri> satirlar, YazOkuluKuralAyarlari ayar)
    {
        if (programKodu is null) return SecilenPuan.Yok;
        var satir = EsasSatir(satirlar.Where(s => s.Yil == yil).ToList(), s => KodEsit(s, programKodu), ayar, normalOgretim: true);
        return Sonuc(satir, TabanPuanKaynagi.OgrencininYili);
    }

    /// <summary>
    /// Karşı programın puanı. Önce öğrencinin yılı; o yılın tablosu yüklü ama programın puanı yoksa (ayar açıksa) yüklü en
    /// son yılın normal öğretim puanı. Öğrencinin yılının tablosu hiç yüklü değilse başka yıla geçilmez (Md. 18).
    /// </summary>
    public static SecilenPuan KarsiPuan(short yil, OsymSatiri secilen, IReadOnlyCollection<short> yukluYillar,
        IReadOnlyCollection<OsymSatiri> satirlar, YazOkuluKuralAyarlari ayar)
    {
        if (!yukluYillar.Contains(yil)) return SecilenPuan.Yok;

        var ogrencininYili = Sonuc(YilinSatiri(yil, normalOgretim: false), TabanPuanKaynagi.OgrencininYili);
        if (ogrencininYili.Puan is not null || !ayar.EnSonYilKullanilir) return ogrencininYili;

        var enSonYil = yukluYillar.Max();
        return enSonYil == yil ? SecilenPuan.Yok : Sonuc(YilinSatiri(enSonYil, normalOgretim: true), TabanPuanKaynagi.EnSonYil);

        OsymSatiri? YilinSatiri(short y, bool normalOgretim)
        {
            var yilinSatirlari = satirlar.Where(s => s.Yil == y).ToList();
            return EsasSatir(yilinSatirlari, s => KodEsit(s, secilen.ProgramKodu), ayar, normalOgretim)
                // Program kodu yıldan yıla değişmiş olabilir; aynı adlı program aranır.
                ?? (yilinSatirlari.Any(s => KodEsit(s, secilen.ProgramKodu)) ? null
                    : EsasSatir(yilinSatirlari, s => AyniProgram(s, secilen) && s.OgretimTuru == secilen.OgretimTuru && s.BursDurumu == secilen.BursDurumu,
                        ayar, normalOgretim));
        }
    }

    /// <summary>
    /// Ölçüte uyan tek satırdan başlar; vakıfta burssuz, gerekiyorsa normal öğretim karşılığına geçer. Karşılık yoksa veya
    /// birden fazlaysa null. Yalnızca esas puan türündeki satırlar karşılaştırılabilir.
    /// </summary>
    private static OsymSatiri? EsasSatir(IReadOnlyList<OsymSatiri> yilinSatirlari, Func<OsymSatiri, bool> olcut,
        YazOkuluKuralAyarlari ayar, bool normalOgretim)
    {
        if (Tek(yilinSatirlari.Where(olcut)) is not { } satir) return null;

        var ogretim = normalOgretim ? OsymOgretimTuru.Normal : satir.OgretimTuru;
        var burs = ayar.VakiftaBurssuzEsas && satir.UniversiteTuru == OsymUniversiteTuru.Vakif ? OsymBursDurumu.Burssuz : satir.BursDurumu;
        var esas = satir.OgretimTuru == ogretim && satir.BursDurumu == burs
            ? satir
            : Tek(yilinSatirlari.Where(s => AyniProgram(s, satir) && s.OgretimTuru == ogretim && s.BursDurumu == burs));
        return esas?.PuanTuru == ayar.EsasPuanTuru ? esas : null;
    }

    private static SecilenPuan Sonuc(OsymSatiri? satir, TabanPuanKaynagi kaynak) =>
        satir?.EnKucukPuan is { } puan ? new SecilenPuan(puan, satir.Yil, satir.TabloId, kaynak) : SecilenPuan.Yok;

    private static OsymSatiri? Tek(IEnumerable<OsymSatiri> satirlar)
    {
        var ilkIki = satirlar.Take(2).ToList();
        return ilkIki.Count == 1 ? ilkIki[0] : null;
    }

    private static bool KodEsit(OsymSatiri satir, string kod) => TurkceKarsilastirma.Esit(satir.ProgramKodu, kod);

    private static bool AyniProgram(OsymSatiri a, OsymSatiri b) =>
        TurkceKarsilastirma.Esit(a.UniversiteAdi, b.UniversiteAdi)
        && TurkceKarsilastirma.Esit(a.BirimAdi ?? "", b.BirimAdi ?? "")
        && TurkceKarsilastirma.Esit(a.ProgramAdi, b.ProgramAdi);
}
