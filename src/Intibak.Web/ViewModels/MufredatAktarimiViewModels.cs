using Intibak.Web.Domain;
using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Web.ViewModels;

/// <summary>Hata raporundaki bir satır: sayfa, Excel satır numarası, sütun ve açıklama.</summary>
public sealed record AktarimBildirimSatiri(string Sayfa, int? Satir, string? Sutun, string Mesaj);

public sealed record AktarimDersSatiri(string Kod, string Ad, byte? Yariyil, string Tur, decimal Kredi, decimal Akts);

/// <summary>Onaydan önce gösterilen özet; bütün sayılar yüklenen dosyadan hesaplanır.</summary>
public sealed class MufredatAktarimOzetiViewModel
{
    public required string Belirtec { get; init; }
    public required string DosyaAdi { get; init; }
    public required string Ad { get; init; }
    public required short? YazOkuluYili { get; init; }
    public required int YazAciliyor { get; init; }
    public required int YazAcilmiyor { get; init; }
    public required int Zorunlu { get; init; }
    public required int OrtakZorunlu { get; init; }
    public required int Secmeli { get; init; }
    public required int Havuz { get; init; }
    public required int SecimKurali { get; init; }
    public required int HavuzDersi { get; init; }
    public required int KaynakFarki { get; init; }
    public required IReadOnlyList<YariyilToplami> Yariyillar { get; init; }
    public required IReadOnlyList<AktarimDersSatiri> Dersler { get; init; }

    public static MufredatAktarimOzetiViewModel Olustur(MufredatOnizlemesi onizleme)
    {
        var m = onizleme.Mufredat;
        return new MufredatAktarimOzetiViewModel
        {
            Belirtec = onizleme.Belirtec,
            DosyaAdi = onizleme.DosyaAdi,
            Ad = m.Ad,
            YazOkuluYili = m.YazOkuluYili,
            YazAciliyor = m.Dersler.Count(d => d.YazOkulu == YazOkuluDurumu.Aciliyor),
            YazAcilmiyor = m.Dersler.Count(d => d.YazOkulu == YazOkuluDurumu.Acilmiyor),
            Zorunlu = m.Dersler.Count(d => d.Tur == DersTuru.Zorunlu),
            OrtakZorunlu = m.Dersler.Count(d => d.Tur == DersTuru.OrtakZorunlu),
            Secmeli = m.Dersler.Count(d => d.Tur == DersTuru.Secmeli),
            Havuz = m.Havuzlar.Count,
            SecimKurali = m.SecimKurallari.Count,
            HavuzDersi = m.HavuzDersleri.Count,
            KaynakFarki = m.KaynakFarklari.Count,
            Yariyillar = MufredatOzeti.YariyilToplamlari(m),
            Dersler = m.Dersler.Select(d => new AktarimDersSatiri(d.Kod, d.Ad, d.Yariyil,
                ListeSecenekleri.DersTurleri.First(t => t.Deger == d.Tur).Ad, d.Kredi, d.Akts)).ToList(),
        };
    }
}

public sealed class MufredatAktarimiViewModel
{
    // Çok hatalı bir dosya sayfayı şişirmesin; kalan sayı ayrıca yazılır.
    public const int EnFazlaBildirim = 200;
    private const int EnUzunSutun = 60;
    private const int EnUzunMesaj = 400;

    public string? Hata { get; init; }
    public IReadOnlyList<AktarimBildirimSatiri> Hatalar { get; private init; } = [];
    public IReadOnlyList<AktarimBildirimSatiri> Uyarilar { get; private init; } = [];
    public int HataSayisi { get; private init; }
    public int UyariSayisi { get; private init; }

    /// <summary>Hatasız dosyanın özeti ve onay formu; hata varsa null.</summary>
    public MufredatAktarimOzetiViewModel? Ozet { get; private init; }

    public static MufredatAktarimiViewModel Olustur(string? hata, IReadOnlyList<AktarimBildirimi> bildirimler, MufredatOnizlemesi? onizleme)
    {
        var hatalar = bildirimler.Where(b => b.Duzey == BildirimDuzeyi.Hata).ToList();
        var uyarilar = bildirimler.Where(b => b.Duzey == BildirimDuzeyi.Uyari).ToList();
        return new MufredatAktarimiViewModel
        {
            Hata = hata,
            Hatalar = hatalar.Take(EnFazlaBildirim).Select(Satir).ToList(),
            Uyarilar = uyarilar.Take(EnFazlaBildirim).Select(Satir).ToList(),
            HataSayisi = hatalar.Count,
            UyariSayisi = uyarilar.Count,
            Ozet = onizleme is null ? null : MufredatAktarimOzetiViewModel.Olustur(onizleme),
        };
    }

    private static AktarimBildirimSatiri Satir(AktarimBildirimi b) =>
        new(b.Sayfa, b.Satir, b.Sutun is null ? null : Kisalt(b.Sutun, EnUzunSutun), Kisalt(b.Mesaj, EnUzunMesaj));

    // Başlık ve kod gibi dosyadan gelen metinler 32.767 karaktere kadar olabilir.
    private static string Kisalt(string metin, int enCok) => metin.Length <= enCok ? metin : metin[..enCok] + "…";
}
