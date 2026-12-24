using Intibak.Web.Domain;

namespace Intibak.Web.ViewModels;

/// <summary>Müfredat tablosundaki bir ders satırı. Yerel kredi ve AKTS ayrı alanlardır.</summary>
public record MufredatDersiSatiri(
    int Id,
    string Kod,
    string Ad,
    DersTuru Tur,
    string TurAdi,
    byte? TeorikSaat,
    byte? UygulamaSaat,
    decimal Kredi,
    decimal Akts,
    string OgretimDili,
    IcerikDurumu IcerikDurumu)
{
    /// <summary>İçerik sayfası yalnızca içerik (tam ya da eksik) varsa açılır.</summary>
    public bool IcerikVar => IcerikDurumu is IcerikDurumu.Mevcut or IcerikDurumu.Eksik;
}

/// <summary>
/// Yarıyıl planındaki kodsuz seçmeli yuva(lar): havuzdan alınacak ders sayısı ve yuva kredisi/AKTS'si. Bir ders değildir;
/// toplamlara seçim sayısı × yuva değeri olarak girer.
/// </summary>
public record SecmeliYuvaSatiri(
    string HavuzKodu,
    string HavuzAdi,
    string HavuzTuru,
    int SecimSayisi,
    decimal? YuvaKredisi,
    decimal? YuvaAkts)
{
    public decimal ToplamKredi => SecimSayisi * (YuvaKredisi ?? 0);
    public decimal ToplamAkts => SecimSayisi * (YuvaAkts ?? 0);
}

/// <summary>Seçmeli ders havuzu ve içindeki dersler; havuzun ilk seçim kuralının yarıyılında gösterilir.</summary>
public record HavuzGorunumu(string Kod, string Ad, string Tur, int SecimSayisi, IReadOnlyList<MufredatDersiSatiri> Dersler);

public record YariyilGorunumu(
    byte Yariyil,
    IReadOnlyList<MufredatDersiSatiri> Dersler,
    IReadOnlyList<SecmeliYuvaSatiri> Yuvalar,
    IReadOnlyList<HavuzGorunumu> Havuzlar)
{
    /// <summary>Yarıyıl toplamı: havuz dışındaki dersler + seçmeli yuvalar (havuzdaki derslerin hepsi değil).</summary>
    public decimal Kredi => Dersler.Sum(d => d.Kredi) + Yuvalar.Sum(y => y.ToplamKredi);

    public decimal Akts => Dersler.Sum(d => d.Akts) + Yuvalar.Sum(y => y.ToplamAkts);
}

public class MufredatViewModel
{
    public required string Ad { get; init; }

    /// <summary>Bölüm tarafından geçerli olarak işaretlenmiş mi; değilse sayfa bunu açıkça belirtir.</summary>
    public required bool Gecerli { get; init; }

    public required IReadOnlyList<YariyilGorunumu> Yariyillar { get; init; }

    /// <summary>Müfredattaki bütün dersler (havuz dersleri dahil).</summary>
    public required int DersSayisi { get; init; }

    /// <summary>İçeriği görüntülenemeyen (henüz eklenmemiş ya da kaynakta olmayan) ders sayısı.</summary>
    public required int IcerigiOlmayanDersSayisi { get; init; }

    public decimal ToplamKredi => Yariyillar.Sum(y => y.Kredi);
    public decimal ToplamAkts => Yariyillar.Sum(y => y.Akts);
}

public class MufredatDersViewModel
{
    public required MufredatDersiSatiri Ders { get; init; }
    public required byte? Yariyil { get; init; }
    public string? HavuzAdi { get; init; }
    public string? Icerik { get; init; }
    public string? IcerikKaynagi { get; init; }
    public DateTime? IcerikAlinmaZamani { get; init; }
}
