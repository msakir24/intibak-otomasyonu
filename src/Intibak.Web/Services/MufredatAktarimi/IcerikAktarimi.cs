using System.Globalization;
using Intibak.Web.Domain;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>İçerik dosyasındaki bir ders kaydı (Bologna anlık görüntüsü).</summary>
public sealed record IcerikKaydi(
    int SatirNo,
    string Kod,
    IcerikDurumu Durum,
    string KaynakAdi,
    string KaynakAdresi,
    DateTime ErisimZamani,
    string? Icerik);

/// <summary>Veritabanındaki bir dersin içerik alanları (plan için okunur).</summary>
public sealed record MevcutDersIcerigi(
    int Id,
    string Kod,
    IcerikDurumu Durum,
    string? Icerik,
    string? Kaynak,
    string? KaynakAdi,
    DateTime? AlinmaZamani);

/// <summary>Planın sonucu: yazılacak kayıtlar ve zaten aynı olduğu için atlanan dersler.</summary>
public sealed record IcerikAktarimPlani(IReadOnlyList<(int DersId, IcerikKaydi Kayit)> Yazilacak, IReadOnlyList<string> Ayni);

/// <summary>
/// Ders içeriği anlık görüntüsünün (ör. Bologna'dan alınmış içerikler) okunması ve aktarım planı (Aşama B5.2).
/// Veritabanına bağlı değildir. Kurallar:
/// <list type="bullet">
/// <item>Eşleştirme yalnızca ders koduyladır (Türkçe kurallarla büyük/küçük harfe duyarsız); dosya, müfredattaki
/// derslerin tamamını tam olarak bir kez kapsamalıdır.</item>
/// <item>Yalnızca içerik alanları yazılır (içerik, durum, kaynak adı ve adresi, erişim zamanı); kod, ad, kredi, AKTS,
/// tür gibi ders bilgileri ve kaynak farkları değişmez.</item>
/// <item>"Bulunamadı" kaydında içerik boştur (uydurulmaz); "Mevcut" ve "Eksik" kaydında içerik doludur.</item>
/// <item>İçeriği zaten aynı olan ders atlanır (tekrar çalıştırma mükerrer yazmaz). İçeriği daha önce başka bir değerle
/// girilmiş ders varsa plan reddedilir; mevcut içerik kontrol edilmeden üzerine yazılmaz.</item>
/// </list>
/// </summary>
public static class IcerikAktarimi
{
    public const string DersKodu = "Ders kodu";
    public const string Durum = "İçerik durumu";
    public const string KaynakAdi = "Kaynak adı";
    public const string KaynakAdresi = "Kaynak adresi";
    public const string ErisimZamani = "Erişim zamanı";
    public const string IcerikSutunu = "İçerik";

    private static readonly string[] Sutunlar = [DersKodu, Durum, KaynakAdi, KaynakAdresi, ErisimZamani, IcerikSutunu];

    public static IReadOnlyList<ListeSecenegi<IcerikDurumu>> Durumlar { get; } =
    [
        new("Mevcut", IcerikDurumu.Mevcut),
        new("Eksik", IcerikDurumu.Eksik),
        new("Bulunamadı", IcerikDurumu.Yok),
    ];

    /// <summary>Dosyayı okur; hata varsa bildirim ekler ve null döner.</summary>
    public static IReadOnlyList<IcerikKaydi>? Oku(AktarimSayfasi sayfa, AktarimBildirimleri b)
    {
        var indeks = new Dictionary<string, int>();
        for (var i = 0; i < sayfa.Basliklar.Count; i++)
        {
            if (Sutunlar.FirstOrDefault(s => TurkceKarsilastirma.AdEsit(s, sayfa.Basliklar[i])) is { } ad && !indeks.TryAdd(ad, i))
            {
                b.HataEkle(sayfa.Ad, sayfa.BaslikSatirNo, ad, $"'{ad}' başlığı birden fazla kez geçiyor.");
            }
        }
        foreach (var eksik in Sutunlar.Where(s => !indeks.ContainsKey(s)))
        {
            b.HataEkle(sayfa.Ad, sayfa.BaslikSatirNo, eksik, $"Zorunlu '{eksik}' sütunu bulunamadı.");
        }
        if (b.HataVarMi) return null;

        var kayitlar = new List<IcerikKaydi>();
        var kodlar = new Dictionary<string, int>(TurkceKarsilastirma.Karsilastirici);
        foreach (var satir in sayfa.Satirlar.Where(s => !s.BosMu))
        {
            HucreKonumu K(string sutun) => new(sayfa.Ad, satir.ExcelSatirNo, sutun);
            HucreDegeri H(string sutun) => satir.Hucre(indeks[sutun]);

            HucreAyristirici.Metin(H(DersKodu), K(DersKodu), b, true, SatirDogrulayici.DersKoduEnUzun, out var kod);
            HucreAyristirici.ListeDegeri(H(Durum), K(Durum), b, true, Durumlar, out var durum);
            HucreAyristirici.Metin(H(KaynakAdi), K(KaynakAdi), b, true, MufredatKurallari.IcerikKaynakAdiEnUzun, out var kaynakAdi);
            HucreAyristirici.Metin(H(KaynakAdresi), K(KaynakAdresi), b, true, MufredatKurallari.IcerikKaynagiEnUzun, out var adres);
            HucreAyristirici.Metin(H(ErisimZamani), K(ErisimZamani), b, true, 40, out var zamanMetni);
            var icerik = H(IcerikSutunu).BosMu ? null : H(IcerikSutunu).Metin!.Trim();

            if (adres is not null && !(Uri.TryCreate(adres, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
            {
                b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, KaynakAdresi, "Kaynak adresi https ile başlayan tam bir adres olmalıdır.");
                adres = null;
            }

            DateTime? zaman = null;
            if (zamanMetni is not null)
            {
                if (DateTime.TryParse(zamanMetni, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var z) && zamanMetni.EndsWith('Z'))
                {
                    zaman = DateTime.SpecifyKind(z, DateTimeKind.Utc);
                }
                else
                {
                    b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, ErisimZamani, "Erişim zamanı UTC olarak yazılmalıdır (ör. 2026-10-30T17:11:54Z).");
                }
            }

            if (durum is { } d && (d == IcerikDurumu.Yok) != (icerik is null))
            {
                b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, IcerikSutunu, d == IcerikDurumu.Yok
                    ? "\"Bulunamadı\" olarak işaretlenen dersin içeriği boş olmalıdır (içerik uydurulmaz)."
                    : "\"Mevcut\" veya \"Eksik\" olarak işaretlenen dersin içeriği boş olamaz.");
            }

            if (kod is not null && !kodlar.TryAdd(kod, satir.ExcelSatirNo))
            {
                b.HataEkle(sayfa.Ad, satir.ExcelSatirNo, DersKodu, $"'{kod}' dosyada birden fazla kez geçiyor (ilki satır {kodlar[kod]}).");
            }

            if (kod is not null && durum is not null && kaynakAdi is not null && adres is not null && zaman is not null)
            {
                kayitlar.Add(new IcerikKaydi(satir.ExcelSatirNo, kod, durum.Value, kaynakAdi, adres, zaman.Value, icerik));
            }
        }

        return b.HataVarMi ? null : kayitlar;
    }

    /// <summary>
    /// Kayıtları veritabanındaki derslerle eşleştirir. Hata varsa bildirim ekler ve null döner (hiçbir şey yazılmamalıdır).
    /// </summary>
    public static IcerikAktarimPlani? PlanHazirla(IReadOnlyList<MevcutDersIcerigi> dersler, IReadOnlyList<IcerikKaydi> kayitlar,
        string sayfaAdi, AktarimBildirimleri b)
    {
        var dersDizini = dersler.ToDictionary(d => d.Kod, TurkceKarsilastirma.Karsilastirici);
        var yazilacak = new List<(int, IcerikKaydi)>();
        var ayni = new List<string>();

        foreach (var k in kayitlar)
        {
            if (!dersDizini.TryGetValue(k.Kod, out var ders))
            {
                b.HataEkle(sayfaAdi, k.SatirNo, DersKodu, $"'{k.Kod}' müfredatta yok.");
                continue;
            }

            if (MufredatKurallari.IcerikTutarsizligi(k.Durum, k.Icerik, k.KaynakAdresi, k.ErisimZamani) is { } tutarsiz)
            {
                b.HataEkle(sayfaAdi, k.SatirNo, Durum, tutarsiz);
                continue;
            }

            if (ders.Durum == k.Durum && ders.Icerik == k.Icerik && ders.Kaynak == k.KaynakAdresi
                && ders.KaynakAdi == k.KaynakAdi && ders.AlinmaZamani == k.ErisimZamani)
            {
                ayni.Add(k.Kod);
            }
            else if (ders.Durum == IcerikDurumu.Alinmadi)
            {
                yazilacak.Add((ders.Id, k));
            }
            else
            {
                b.HataEkle(sayfaAdi, k.SatirNo, DersKodu,
                    $"'{k.Kod}' dersinin içeriği daha önce başka bir değerle kaydedilmiş; kontrol edilmeden üzerine yazılmaz.");
            }
        }

        var dosyadakiler = kayitlar.Select(k => k.Kod).ToHashSet(TurkceKarsilastirma.Karsilastirici);
        foreach (var eksik in dersler.Where(d => !dosyadakiler.Contains(d.Kod)))
        {
            b.HataEkle(sayfaAdi, null, DersKodu, $"Müfredattaki '{eksik.Kod}' dersi dosyada yok; dosya bütün dersleri kapsamalıdır.");
        }

        return b.HataVarMi ? null : new IcerikAktarimPlani(yazilacak, ayni);
    }
}
