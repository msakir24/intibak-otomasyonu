using Intibak.Web.Domain;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services;

/// <summary>Müfredat listesi sorgusunun düz sonucu (varlık değil; yalnızca listede gösterilen alanlar).</summary>
public sealed record MufredatListeKaydi(
    int Id,
    string Ad,
    bool Gecerli,
    decimal? ProgramAkts,
    DateTime OlusturulmaZamani,
    int DersSayisi,
    int HavuzSayisi);

/// <summary>Bir dersin bir yıl için yaz okulu kaydı (sorgudan gelen düz değer).</summary>
public sealed record YazOkuluKaydi(short Yil, YazOkuluDurumu Durum);

/// <summary>
/// Bölüm paneli müfredat ekranlarının modellerini kurar. Veritabanına bağlı değildir: servis sorguları çalıştırır ve
/// sonucu buraya verir; testler aynı fonksiyonları bellekteki verilerle çağırır.
/// </summary>
public static class MufredatYonetimiGorunumu
{
    /// <summary>
    /// Sıralama: geçerli müfredat başta, ardından en yeni oluşturulan; eşitlikte yüksek kimlik önce. Tarihler Türkiye saatiyle
    /// <c>dd.MM.yyyy</c> biçiminde yazılır.
    /// </summary>
    public static MufredatListesiViewModel Liste(IEnumerable<MufredatListeKaydi> kayitlar)
    {
        ArgumentNullException.ThrowIfNull(kayitlar);

        return new MufredatListesiViewModel
        {
            Satirlar = kayitlar
                .OrderByDescending(k => k.Gecerli)
                .ThenByDescending(k => k.OlusturulmaZamani)
                .ThenByDescending(k => k.Id)
                .Select(k => new MufredatListeSatiri(
                    k.Id, k.Ad, k.Gecerli, k.DersSayisi, k.HavuzSayisi, k.ProgramAkts,
                    TurkiyeZamani.Tarih(k.OlusturulmaZamani)))
                .ToList(),
        };
    }

    /// <summary>
    /// Yıl bazında yaz okulu özeti (yıla göre artan). Kaydı olmayan ders "Belirtilmedi" sayılır; bu, açılmıyor anlamına gelmez.
    /// Hiç kayıt yoksa liste boştur (ekran bunu "durum girilmemiş" diye gösterir).
    /// </summary>
    public static IReadOnlyList<YazOkuluYiliOzeti> YazOkulu(IEnumerable<YazOkuluKaydi> kayitlar, int dersSayisi)
    {
        ArgumentNullException.ThrowIfNull(kayitlar);

        return kayitlar
            .GroupBy(k => k.Yil)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var aciliyor = g.Count(k => k.Durum == YazOkuluDurumu.Aciliyor);
                var acilmiyor = g.Count(k => k.Durum == YazOkuluDurumu.Acilmiyor);
                return new YazOkuluYiliOzeti(g.Key, aciliyor, acilmiyor, Math.Max(0, dersSayisi - aciliyor - acilmiyor));
            })
            .ToList();
    }

    /// <summary>Havuz özetleri: önce kod sırasıyla; her havuzun kuralları yarıyıl, sonra sıra ile.</summary>
    public static IReadOnlyList<HavuzOzeti> Havuzlar(Mufredat mufredat, IReadOnlyDictionary<int, string> havuzTurleri)
    {
        ArgumentNullException.ThrowIfNull(mufredat);
        ArgumentNullException.ThrowIfNull(havuzTurleri);

        return mufredat.SecmeliHavuzlar
            .OrderBy(h => h.Kod, StringComparer.Ordinal)
            .Select(h => new HavuzOzeti(
                h.Kod, h.Ad, havuzTurleri.GetValueOrDefault(h.HavuzTuruId, ""), h.HavuzDersleri.Count,
                h.SecimKurallari.OrderBy(k => k.Yariyil).ThenBy(k => k.Sira)
                    .Select(k => new SecimKuraliOzeti(k.Yariyil, k.SecimSayisi)).ToList()))
            .ToList();
    }

    /// <param name="mufredat">Dersleri, havuzları, seçim kuralları ve havuz–ders bağlantıları (Ders dahil) yüklü müfredat.</param>
    public static MufredatYonetimDetayiViewModel Ayrinti(
        Mufredat mufredat,
        IReadOnlyDictionary<int, string> diller,
        IReadOnlyDictionary<int, string> havuzTurleri,
        IEnumerable<YazOkuluKaydi> yazOkuluKayitlari)
    {
        ArgumentNullException.ThrowIfNull(mufredat);

        return new MufredatYonetimDetayiViewModel
        {
            Id = mufredat.Id,
            Ad = mufredat.Ad,
            Gecerli = mufredat.Gecerli,
            ProgramAkts = mufredat.ProgramAkts,
            OlusturulmaTarihi = TurkiyeZamani.Tarih(mufredat.OlusturulmaZamani),
            DersSayisi = mufredat.Dersler.Count,
            Plan = MufredatGorunumu.Olustur(mufredat, diller, havuzTurleri),
            Havuzlar = Havuzlar(mufredat, havuzTurleri),
            YazOkulu = YazOkulu(yazOkuluKayitlari, mufredat.Dersler.Count),
        };
    }
}
