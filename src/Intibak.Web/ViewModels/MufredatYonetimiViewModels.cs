namespace Intibak.Web.ViewModels;

/// <summary>Bölüm paneli müfredat listesindeki bir satır (salt okunur). Tarih ve AKTS ekranda gösterilecek biçimdedir.</summary>
public sealed record MufredatListeSatiri(
    int Id,
    string Ad,
    bool Gecerli,
    int DersSayisi,
    int HavuzSayisi,
    decimal? ProgramAkts,
    string OlusturulmaTarihi)
{
    public string GecerlilikAdi => Gecerli ? "Geçerli" : "Geçerli değil";

    /// <summary>Program AKTS; girilmediyse "—" (boş değer sıfır gibi gösterilmez).</summary>
    public string ProgramAktsMetni => MufredatYonetimiBicimi.Akts(ProgramAkts);
}

public sealed class MufredatListesiViewModel
{
    public required IReadOnlyList<MufredatListeSatiri> Satirlar { get; init; }

    /// <summary>Sistemde bir geçerli müfredat var mı; yoksa liste bunu açıkça belirtir.</summary>
    public bool GecerliVar => Satirlar.Any(s => s.Gecerli);

    /// <summary>İçe aktarma bağlantısı yalnızca yetkili kullanıcıya (bölüm başkanı) gösterilir.</summary>
    public bool IceAktarabilir { get; set; }
}

/// <summary>Bir havuzdaki bir yarıyıl seçim kuralı: "5. yarıyıl: 2 ders".</summary>
public sealed record SecimKuraliOzeti(byte Yariyil, int SecimSayisi)
{
    public string Metin => $"{Yariyil}. yarıyıl: {SecimSayisi} ders";
}

/// <summary>Seçmeli havuz özeti: tür, içindeki ders sayısı ve hangi yarıyılda kaç ders seçileceği.</summary>
public sealed record HavuzOzeti(
    string Kod,
    string Ad,
    string Tur,
    int DersSayisi,
    IReadOnlyList<SecimKuraliOzeti> Kurallar);

/// <summary>
/// Bir yaz dönemi (yıl) için müfredattaki derslerin yaz okulu durumu dağılımı. "Belirtilmedi", o yıl için kaydı olmayan
/// derslerdir; açılmıyor demek değildir (kayıt yoksa durum tahmin edilmez).
/// </summary>
public sealed record YazOkuluYiliOzeti(short Yil, int Aciliyor, int Acilmiyor, int Belirtilmedi);

public sealed class MufredatYonetimDetayiViewModel
{
    public required int Id { get; init; }
    public required string Ad { get; init; }
    public required bool Gecerli { get; init; }
    public required decimal? ProgramAkts { get; init; }
    public required string OlusturulmaTarihi { get; init; }
    public required int DersSayisi { get; init; }

    /// <summary>Yarıyıllara göre dersler, seçmeli yuvalar ve toplamlar (öğrenci sayfasıyla aynı oluşturucudan).</summary>
    public required MufredatViewModel Plan { get; init; }

    public required IReadOnlyList<HavuzOzeti> Havuzlar { get; init; }

    public required IReadOnlyList<YazOkuluYiliOzeti> YazOkulu { get; init; }

    public string GecerlilikAdi => Gecerli ? "Geçerli" : "Geçerli değil";

    public string ProgramAktsMetni => MufredatYonetimiBicimi.Akts(ProgramAkts);

    /// <summary>Etkinleştirme alanı; geçerli müfredatta ve yetkisiz kullanıcıda null (hiç gösterilmez).</summary>
    public MufredatEtkinlestirmeGorunumu? Etkinlestirme { get; set; }
}

/// <summary>
/// Müfredat ayrıntısındaki etkinleştirme alanı. <paramref name="Engeller"/> doluysa etkinleştirme yapılamaz ve düğme
/// kapalıdır; nedenler denetim raporundan gelir. <paramref name="GirilenAkts"/> hatalı denemede alanı yeniden doldurur.
/// </summary>
public sealed record MufredatEtkinlestirmeGorunumu(
    IReadOnlyList<string> Engeller,
    IReadOnlyList<string> Ayrintilar,
    string? GirilenAkts);

/// <summary>Müfredat yönetim ekranlarında ortak sayı biçimleri (tr-TR: virgüllü ondalık).</summary>
public static class MufredatYonetimiBicimi
{
    private static readonly System.Globalization.CultureInfo Tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

    public static string Akts(decimal? deger) => deger is { } d ? Sayi(d) : "—";

    public static string Sayi(decimal deger) => deger.ToString("0.##", Tr);
}
