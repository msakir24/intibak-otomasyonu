using Intibak.Web.Domain;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>Bir ön kontrolün sonucu (Md. 18). Kesin onay veya ret değildir; başvurunun durumunu değiştirmez.</summary>
public enum KontrolSonucu
{
    Uygun,
    Uyusmazlik,
    KontrolEdilemedi,
}

/// <summary>Kontroller Md. 18'deki yazılış sırasındadır; gerekçe önerisindeki "ilk uyuşmazlık" bu sıraya göredir (Md. 19).</summary>
public enum KontrolKodu
{
    Kredi,
    OgretimDili,
    TabanPuan,
    BolumdeAcilma,
    NotYukseltme,
    Staj,
    BaharKaydi,
    OnKosul,
    YillikVeyaBitirme,
    UstYariyil,
    DonemlikYuk,
    BirikimliYuk,
}

/// <param name="EsasBolumceDogrulanmali">Taban puan karşılaştırmasının esası bölümce doğrulanmalı (Md. 18).</param>
/// <param name="Not">Sonuç ne olursa olsun gösterilmesi gereken hatırlatma (ör. sistemin göremediği veri).</param>
public sealed record OnKontrol(KontrolKodu Kod, KontrolSonucu Sonuc, string Aciklama, bool EsasBolumceDogrulanmali = false, string? Not = null)
{
    public string Ad => YazOkuluMetinleri.KontrolAdi(Kod);
}

/// <summary>
/// ÖBİS'ten gelecek akademik bilgiler (R-Y Md. 9). Bağlantı yokken hepsi boştur ve ilgili kontroller "kontrol edilemedi"
/// verir; öğrenci beyanı yerine geçmez (Karar Y-12, Y-15, geçici).
/// </summary>
/// <param name="Sinif">Öğrencinin sınıfı; 0 = hazırlık.</param>
public sealed record AkademikDurum(int? Sinif, bool? AltSiniflarBasarili, bool? BaharKaydiVar)
{
    public static AkademikDurum Bilinmiyor { get; } = new(null, null, null);
}

/// <summary>Müfredat modelinde henüz bulunmayan ders nitelikleri (R-Y Md. 9/1); bilinmiyorsa boş.</summary>
public sealed record DersNitelikleri(bool? OnKosulSaglandi, bool? YillikVeyaBitirme)
{
    public static DersNitelikleri Bilinmiyor { get; } = new(null, null);
}

public sealed record KartKontrolleri(int KartId, IReadOnlyList<OnKontrol> Kontroller);

/// <summary>Başvurunun bütün ön kontrolleri: kart bazında ve başvuru genelinde (yük sınırları).</summary>
public sealed record BasvuruKontrolleri(IReadOnlyList<KartKontrolleri> Kartlar, IReadOnlyList<OnKontrol> Genel)
{
    public IReadOnlyList<OnKontrol> KartinKontrolleri(int kartId) => Kartlar.Single(k => k.KartId == kartId).Kontroller;
}

/// <summary>
/// Ekranda gösterim: sorunlar ayrı satırlarda, uygun görünenler tek özet satırında (Md. 18). Notlar her durumda gösterilir;
/// uygun görünen kontrolün hatırlatması özet satırında kaybolmaz.
/// </summary>
public sealed record KontrolOzeti(IReadOnlyList<OnKontrol> Sorunlar, string? UygunOzeti, IReadOnlyList<string> Notlar);

/// <summary>
/// Yaz okulu ön kontrolleri (Yönerge Md. 18, R-Y Md. 9, 10, 12): saf ve deterministik, veritabanına bağlı değil. Aynı
/// girdi hep aynı sonucu verir; bu yüzden sonuçlar saklanmaz. Muafiyetin 1 AKTS toleransı ve %80 içerik eşiği burada
/// yoktur (Y18.13).
/// </summary>
public static class YazOkuluOnKontrolleri
{
    /// <summary><c>OgretimDilleri</c> referans kaydı (OgretimDiliConfiguration).</summary>
    public const int IngilizceId = 2;

    /// <param name="dersDurumlari">Bölüm derslerinin o yaz için açılma kaydı; kayıt yoksa sözlükte bulunmaz (= Belirtilmedi).</param>
    public static BasvuruKontrolleri Hesapla(YazOkuluBasvurusu b, IReadOnlyDictionary<int, YazOkuluDurumu> dersDurumlari,
        YazOkuluKuralAyarlari ayar, AkademikDurum? akademik = null, IReadOnlyDictionary<int, DersNitelikleri>? nitelikler = null)
    {
        akademik ??= AkademikDurum.Bilinmiyor;
        var kartlar = b.Kartlar.OrderBy(k => k.Sira).ToList();
        var ustGuz = 0;
        var ustBahar = 0;
        var kartSonuclari = new List<KartKontrolleri>();
        foreach (var k in kartlar)
        {
            var nitelik = nitelikler?.GetValueOrDefault(k.DersId) ?? DersNitelikleri.Bilinmiyor;
            var ustSira = 0;
            if (k.DersYariyili is { } yariyil && akademik.Sinif is { } sinif && Sinif(yariyil) > sinif)
                ustSira = yariyil % 2 == 1 ? ++ustGuz : ++ustBahar;

            kartSonuclari.Add(new KartKontrolleri(k.Id,
            [
                Kredi(k.YerelKredi, k.DersKredisi),
                OgretimDili(k.DersOgretimDiliId, k.KarsiOgretimDiliId),
                TabanPuan(b, k),
                BolumdeAcilma(dersDurumlari.TryGetValue(k.DersId, out var durum) ? durum : null),
                NotYukseltme(k.DersDurumu, k.MevcutNot, ayar),
                Staj(b.StajDurumu, b.StajBaslangic, b.StajBitis, k.YazOkuluBaslangic, k.YazOkuluBitis),
                BaharKaydi(akademik.BaharKaydiVar),
                OnKosul(nitelik.OnKosulSaglandi),
                YillikVeyaBitirme(nitelik.YillikVeyaBitirme),
                UstYariyil(k.DersYariyili, ustSira, akademik, b.Gano, ayar),
            ]));
        }

        return new BasvuruKontrolleri(kartSonuclari,
        [
            DonemlikYuk(kartlar.Select(k => ((decimal?)k.YerelKredi, k.KarsiAkts)).ToList(), b.SuYazOkuluKredi, b.SuYazOkuluAkts,
                b.MezuniyetBeyani, ayar),
            BirikimliYuk(kartlar.Select(k => ((decimal?)k.YerelKredi, k.KarsiAkts)).ToList(), b.OncekiYazOkuluKredi, b.OncekiYazOkuluAkts, ayar),
        ]);
    }

    public static KontrolOzeti Ozetle(IEnumerable<OnKontrol> kontroller)
    {
        var tumu = kontroller.ToList();
        var uygun = tumu.Where(k => k.Sonuc == KontrolSonucu.Uygun && !k.EsasBolumceDogrulanmali).Select(k => k.Ad).ToList();
        return new KontrolOzeti(
            tumu.Where(k => k.Sonuc != KontrolSonucu.Uygun || k.EsasBolumceDogrulanmali).ToList(),
            uygun.Count == 0 ? null : $"Uygun görünüyor: {string.Join(", ", uygun)}.",
            tumu.Where(k => k.Not is not null).Select(k => k.Not!).ToList());
    }

    /// <summary>Y18.2: karşı dersin yerel kredisi bölüm dersinin kredisine eşit veya yüksek olmalı. AKTS sonuca girmez.</summary>
    public static OnKontrol Kredi(decimal? yerelKredi, decimal dersKredisi) => yerelKredi switch
    {
        null => Edilemedi(KontrolKodu.Kredi, "Karşı dersin yerel kredisi girilmemiş."),
        { } y when y >= dersKredisi => Uygun(KontrolKodu.Kredi, $"Karşı dersin kredisi ({Yaz(y)}) bölüm dersinin kredisini ({Yaz(dersKredisi)}) karşılıyor."),
        { } y => Uyusmazlik(KontrolKodu.Kredi, $"Karşı dersin yerel kredisi ({Yaz(y)}) bölüm dersinin kredisinden ({Yaz(dersKredisi)}) düşük."),
    };

    /// <summary>Y18.3: bölümde İngilizce verilen ders farklı dilde alınamaz; diğer dersler her dilde alınabilir.</summary>
    public static OnKontrol OgretimDili(int dersDiliId, int? karsiDilId)
    {
        if (dersDiliId != IngilizceId) return Uygun(KontrolKodu.OgretimDili, "Bölüm dersi için öğretim dili koşulu yok.");
        return karsiDilId switch
        {
            null => Edilemedi(KontrolKodu.OgretimDili, "Karşı dersin öğretim dili girilmemiş."),
            IngilizceId => Uygun(KontrolKodu.OgretimDili, "İki ders de İngilizce."),
            _ => Uyusmazlik(KontrolKodu.OgretimDili, "Bölümde İngilizce verilen ders farklı bir dilde alınamaz."),
        };
    }

    private static OnKontrol TabanPuan(YazOkuluBasvurusu b, YazOkuluDersKarti k)
    {
        if (k.OgrenciBeyani)
        {
            return Edilemedi(KontrolKodu.TabanPuan,
                "Karşı program ÖSYM listesinden seçilmedi (öğrenci beyanı); taban puanı karşılaştırılamadı.") with
            { EsasBolumceDogrulanmali = EsasDogrulanmaliMi(b) };
        }

        var sonuc = TabanPuan(b.KendiTabanPuani, k.KarsiTabanPuani, EsasDogrulanmaliMi(b));
        return k.KarsiPuanKaynagi == TabanPuanKaynagi.EnSonYil && b.KendiTabanPuani is not null
            ? sonuc with { Aciklama = $"{sonuc.Aciklama} Karşı programın {b.YerlestigiYil} puanı olmadığı için {k.KarsiPuanKaynakYili} puanı kullanıldı." }
            : sonuc;
    }

    /// <summary>Y18.5 ve Karar Y-1: geçişle gelenlerde ya da numara yılı profildeki giriş yılından farklıysa esas doğrulanmalıdır.</summary>
    public static bool EsasDogrulanmaliMi(YazOkuluBasvurusu b) =>
        b.GirisTuru is not (GirisTuru.Yks or GirisTuru.DikeyGecis) || b.YerlestigiYil != b.ProfilGirisYili;

    /// <summary>Y18.4, Y18.6: karşı programın puanı öğrencinin programının puanından yüksek olmalı; eşitlik yetmez, yuvarlama yok.</summary>
    public static OnKontrol TabanPuan(decimal? kendi, decimal? karsi, bool esasDogrulanmali)
    {
        var sonuc = (kendi, karsi) switch
        {
            (null, _) => Edilemedi(KontrolKodu.TabanPuan,
                "Öğrencinin programının taban puanı yok: yerleştiği yılın ÖSYM tablosu yüklenmemiş veya program tabloda bulunamadı."),
            (_, null) => Edilemedi(KontrolKodu.TabanPuan,
                "Karşı programın karşılaştırılabilir taban puanı yok: ilgili yılın ÖSYM tablosu yüklenmemiş veya program tabloda bulunamadı."),
            ({ } a, { } y) when y > a => Uygun(KontrolKodu.TabanPuan, $"Karşı programın taban puanı ({Puan(y)}) öğrencinin programınınkinden ({Puan(a)}) yüksek."),
            ({ } a, { } y) when y == a => Uyusmazlik(KontrolKodu.TabanPuan, $"Taban puanlar eşit ({Puan(a)}); karşı programın puanı daha yüksek olmalı."),
            var (a, y) => Uyusmazlik(KontrolKodu.TabanPuan, $"Karşı programın taban puanı ({Puan(y!.Value)}) öğrencinin programınınkinden ({Puan(a!.Value)}) düşük."),
        };
        return sonuc with { EsasBolumceDogrulanmali = esasDogrulanmali };
    }

    /// <summary>Y18.7, Karar Y-17 (geçici): sistemde yalnızca bölümün verisi var, üniversite geneli komisyona hatırlatılır.</summary>
    public static OnKontrol BolumdeAcilma(YazOkuluDurumu? durum) => durum switch
    {
        YazOkuluDurumu.Aciliyor => Uyusmazlik(KontrolKodu.BolumdeAcilma, "Ders bu yaz bölümümüzde açılıyor."),
        YazOkuluDurumu.Acilmiyor => Uygun(KontrolKodu.BolumdeAcilma, "Ders bu yaz bölümümüzde açılmıyor.") with
        {
            Not = "Dersin üniversitenin diğer birimlerinde açılıp açılmadığı komisyonca kontrol edilmelidir.",
        },
        _ => Edilemedi(KontrolKodu.BolumdeAcilma, "Dersin bu yaz bölümümüzde açılıp açılmadığı belirtilmemiş."),
    };

    /// <summary>
    /// Y18.8: not yükseltmede mevcut not BB'den düşük olmalı. DC'nin başarılı sayılıp sayılmadığı Yönetmelik görülmeden
    /// bilinmiyor; notsuz başarılı BB ile karşılaştırılamaz (Karar Y-6, geçici). FF ve F kartın kaydında reddedilir.
    /// </summary>
    public static OnKontrol NotYukseltme(YazOkuluDersDurumu durum, HarfNotu? not, YazOkuluKuralAyarlari ayar)
    {
        if (durum != YazOkuluDersDurumu.NotYukseltme) return Uygun(KontrolKodu.NotYukseltme, "Not yükseltme değil.");
        return not switch
        {
            null => Edilemedi(KontrolKodu.NotYukseltme, "Not yükseltilmek istenen dersin mevcut notu girilmemiş."),
            HarfNotu.NotsuzBasarili => Edilemedi(KontrolKodu.NotYukseltme, "Notsuz başarılı ders harf notuyla karşılaştırılamaz."),
            HarfNotu.DC => Edilemedi(KontrolKodu.NotYukseltme, "DC notunun not yükseltmeye uygunluğu komisyonca değerlendirilmelidir."),
            HarfNotu.FF or HarfNotu.F => Edilemedi(KontrolKodu.NotYukseltme, "Başarısız ders not yükseltme değildir; ders durumu düzeltilmelidir."),
            // Harf notları yüksekten düşüğe sıralı numaralıdır (AA = 1 … CC = 5).
            { } n when n > ayar.NotYukseltmeEsigi => Uygun(KontrolKodu.NotYukseltme, $"Mevcut not ({n}) {ayar.NotYukseltmeEsigi} notundan düşük."),
            { } n => Uyusmazlik(KontrolKodu.NotYukseltme, $"Not yükseltme için mevcut not {ayar.NotYukseltmeEsigi} notundan düşük olmalı; mevcut not {n}."),
        };
    }

    /// <summary>Y18.9: aralıklar kapalıdır; aynı gün biten ve başlayan dönemler de çakışır (Karar Y-10, geçici).</summary>
    public static OnKontrol Staj(StajDurumu? durum, DateOnly? stajBaslangic, DateOnly? stajBitis, DateOnly? yazBaslangic, DateOnly? yazBitis)
    {
        if (durum == StajDurumu.Yok) return Uygun(KontrolKodu.Staj, "Staj yok.");
        if (durum is null || stajBaslangic is not { } sb || stajBitis is not { } ss || yazBaslangic is not { } yb || yazBitis is not { } ys)
            return Edilemedi(KontrolKodu.Staj, "Staj veya yaz okulu tarihleri eksik.");

        return sb <= ys && yb <= ss
            ? Uyusmazlik(KontrolKodu.Staj, $"Staj ({Aralik(sb, ss)}) ile yaz okulu ({Aralik(yb, ys)}) tarihleri çakışıyor.")
            : Uygun(KontrolKodu.Staj, "Staj ile yaz okulu tarihleri çakışmıyor.");
    }

    // Y18.10: üç koşul R-Y Md. 9/1'de şarttır; veri yokken gizlenmez (Karar Y-12, geçici).

    public static OnKontrol BaharKaydi(bool? kayitVar) => VeriVarsa(KontrolKodu.BaharKaydi, kayitVar,
        "Bahar yarıyılında ders kaydı var.", "Bahar yarıyılında ders kaydı yok.",
        "Bahar yarıyılı ders kaydı bilgisi sistemde yok.");

    public static OnKontrol OnKosul(bool? saglandi) => VeriVarsa(KontrolKodu.OnKosul, saglandi,
        "Dersin ön koşulu yok veya sağlanmış.", "Dersin ön koşulu sağlanmamış.",
        "Dersin ön koşul bilgisi sistemde yok.");

    public static OnKontrol YillikVeyaBitirme(bool? yillikVeyaBitirme) => VeriVarsa(KontrolKodu.YillikVeyaBitirme, !yillikVeyaBitirme,
        "Ders yıllık ders, bitirme çalışması veya bitirme ödevi değil.", "Yıllık ders, bitirme çalışması ve bitirme ödevi yaz okulunda alınamaz.",
        "Dersin yıllık ders veya bitirme çalışması olup olmadığı sistemde kayıtlı değil.");

    /// <summary>
    /// YR9.4: üst yarıyıl dersi için alt sınıfların tümü başarılı, GANO en az 3, en çok 2 güz + 2 bahar dersi ve yalnızca
    /// bir üst sınıf. Kesinleşen bir engel varsa diğer bilgiler eksik olsa da uyuşmazlıktır.
    /// </summary>
    /// <param name="ustYariyilSirasi">Bu dersin, başvurudaki aynı dönem (güz/bahar) üst yarıyıl dersleri içindeki sırası.</param>
    public static OnKontrol UstYariyil(byte? dersYariyili, int ustYariyilSirasi, AkademikDurum akademik, decimal? gano, YazOkuluKuralAyarlari ayar)
    {
        const KontrolKodu kod = KontrolKodu.UstYariyil;
        if (dersYariyili is not { } yariyil) return Edilemedi(kod, "Dersin yarıyılı belirli değil (seçmeli ders); üst yarıyıl dersi olup olmadığı belirlenemedi.");
        if (akademik.Sinif is not { } sinif) return Edilemedi(kod, "Öğrencinin sınıfı ÖBİS'ten alınamadığı için üst yarıyıl koşulları kontrol edilemedi.");

        var fark = Sinif(yariyil) - sinif;
        if (fark <= 0) return Uygun(kod, "Üst yarıyıl dersi değil.");
        if (sinif == 0) return Uyusmazlik(kod, "Hazırlık sınıfındaki öğrenci üst yarıyıldan ders alamaz.");
        if (fark > ayar.UstSinifFarki) return Uyusmazlik(kod, "Yalnızca bir üst sınıftan ders alınabilir.");
        if (ustYariyilSirasi > ayar.UstYariyilDersSayisi)
            return Uyusmazlik(kod, $"Üst yarıyıllardan en çok {ayar.UstYariyilDersSayisi} güz ve {ayar.UstYariyilDersSayisi} bahar dersi alınabilir.");
        if (akademik.AltSiniflarBasarili == false) return Uyusmazlik(kod, "Alt sınıflarda başarısız ders varken üst yarıyıldan ders alınamaz.");
        if (gano < ayar.UstYariyilEnAzGano) return Uyusmazlik(kod, $"Üst yarıyıldan ders için GANO en az {ayar.UstYariyilEnAzGano.ToString("0.00", YazOkuluMetinleri.Tr)} olmalı.");
        return gano is null || akademik.AltSiniflarBasarili is null
            ? Edilemedi(kod, "GANO veya alt sınıfların başarı durumu ÖBİS'ten alınamadı.")
            : Uygun(kod, "Üst yarıyıl koşulları sağlanıyor.");
    }

    /// <summary>
    /// Y18.11, YR9.2b: kredi ve AKTS sınırı birlikte aranır; biri aşılırsa uyuşmazlık. Toplam, karşı dersin yerel kredisi
    /// ve AKTS'sidir (kullanıcı kararı K-02). Bilinen değerler sınırı aşmıyor ama eksik değer varsa "kontrol edilemedi".
    /// </summary>
    public static OnKontrol DonemlikYuk(IReadOnlyCollection<(decimal? Kredi, decimal? Akts)> dersler, decimal? suKredi, decimal? suAkts,
        bool mezuniyetBeyani, YazOkuluKuralAyarlari ayar)
    {
        const KontrolKodu kod = KontrolKodu.DonemlikYuk;
        var sinir = ayar.DonemSiniri(mezuniyetBeyani);
        var krediAsildi = Asildi(dersler.Select(d => d.Kredi), suKredi ?? 0, sinir.Kredi);
        var aktsAsildi = Asildi(dersler.Select(d => d.Akts), suAkts ?? 0, sinir.Akts);
        var metin = $"{dersler.Count} ders, {Yaz(dersler.Sum(d => d.Kredi ?? 0) + (suKredi ?? 0))} kredi, " +
                    $"{Yaz(dersler.Sum(d => d.Akts ?? 0) + (suAkts ?? 0))} AKTS; sınır {sinir.Ders} ders, {Yaz(sinir.Kredi)} kredi, {Yaz(sinir.Akts)} AKTS.";
        var not = suKredi is null || suAkts is null
            ? "Aynı yaz Selçuk Üniversitesinde alınan dersler beyan edilmediği için dönemlik toplam yalnızca bu başvurudaki derslerle hesaplandı."
            : null;

        var sonuc = (dersler.Count > sinir.Ders | krediAsildi | aktsAsildi) switch
        {
            true => Uyusmazlik(kod, $"Dönemlik sınır aşılıyor: {metin}"),
            false => Uygun(kod, $"Dönemlik sınır aşılmıyor: {metin}"),
            null => Edilemedi(kod, $"Bazı derslerin AKTS veya kredi değeri olmadığı için dönemlik sınır kontrol edilemedi. Bilinen toplam: {metin}"),
        };
        return sonuc with { Not = not };
    }

    /// <summary>
    /// Y18.12: önceki yılların beyanı ile bu başvurunun kartları birlikte sayılır; yalnızca başka üniversiteler kapsamdadır
    /// ve mezuniyet beyanı sınırı değiştirmez (Karar Y-5, geçici).
    /// </summary>
    public static OnKontrol BirikimliYuk(IReadOnlyCollection<(decimal? Kredi, decimal? Akts)> dersler, decimal? oncekiKredi, decimal? oncekiAkts,
        YazOkuluKuralAyarlari ayar)
    {
        const KontrolKodu kod = KontrolKodu.BirikimliYuk;
        var kredi = Asildi(dersler.Select(d => d.Kredi).Append(oncekiKredi), 0, ayar.BirikimliKredi);
        var akts = Asildi(dersler.Select(d => d.Akts).Append(oncekiAkts), 0, ayar.BirikimliAkts);
        var asildi = ayar.BirikimliYorum switch
        {
            BirikimliSinirYorumu.BiriAsilirsa => kredi | akts,
            BirikimliSinirYorumu.IkisiBirdenAsilirsa => kredi & akts,
            BirikimliSinirYorumu.YalnizcaKredi => kredi,
            BirikimliSinirYorumu.YalnizcaAkts => akts,
            _ => throw new InvalidOperationException($"Tanınmayan sınır yorumu: {ayar.BirikimliYorum}"),
        };
        var metin = $"öğrenim süresince başka üniversitelerden {Yaz(dersler.Sum(d => d.Kredi ?? 0) + (oncekiKredi ?? 0))} kredi, " +
                    $"{Yaz(dersler.Sum(d => d.Akts ?? 0) + (oncekiAkts ?? 0))} AKTS; yönergedeki sınır {Yaz(ayar.BirikimliKredi)} kredi-saat veya {Yaz(ayar.BirikimliAkts)} AKTS.";

        return asildi switch
        {
            true => Uyusmazlik(kod, $"Birikimli sınır aşılıyor: {metin}"),
            false => Uygun(kod, $"Birikimli sınır aşılmıyor: {metin}"),
            null => Edilemedi(kod, $"Bazı kredi veya AKTS değerleri olmadığı için birikimli sınır kontrol edilemedi. Bilinen toplam: {metin}"),
        };
    }

    /// <summary>Yarıyılın sınıfı: 1–2 → 1, 3–4 → 2 …</summary>
    private static int Sinif(byte yariyil) => (yariyil + 1) / 2;

    // Üç değerli: bilinen toplam sınırı aşıyorsa true, aşmıyor ama eksik değer varsa null. Değerler negatif olamaz.
    private static bool? Asildi(IEnumerable<decimal?> degerler, decimal ek, decimal sinir)
    {
        var liste = degerler.ToList();
        if (liste.Sum(d => d ?? 0) + ek > sinir) return true;
        return liste.Contains(null) ? null : false;
    }

    private static OnKontrol VeriVarsa(KontrolKodu kod, bool? uygun, string uygunMetni, string uyusmazlikMetni, string veriYokMetni) => uygun switch
    {
        true => Uygun(kod, uygunMetni),
        false => Uyusmazlik(kod, uyusmazlikMetni),
        null => Edilemedi(kod, veriYokMetni),
    };

    private static OnKontrol Uygun(KontrolKodu kod, string aciklama) => new(kod, KontrolSonucu.Uygun, aciklama);
    private static OnKontrol Uyusmazlik(KontrolKodu kod, string aciklama) => new(kod, KontrolSonucu.Uyusmazlik, aciklama);
    private static OnKontrol Edilemedi(KontrolKodu kod, string aciklama) => new(kod, KontrolSonucu.KontrolEdilemedi, aciklama);

    private static string Yaz(decimal deger) => DersKurallari.Yaz(deger);
    private static string Puan(decimal deger) => deger.ToString("0.#####", YazOkuluMetinleri.Tr);
    private static string Aralik(DateOnly a, DateOnly b) => $"{YazOkuluMetinleri.Tarih(a)}–{YazOkuluMetinleri.Tarih(b)}";
}
