using System.Globalization;
using Intibak.Web.Domain;

namespace Intibak.Web.Services.Komisyon;

/// <summary>
/// Öğrencinin muafiyet talep ettiği transkript dersi (eşleştirmenin kaynak tarafı). <see cref="HaftalikSaat"/> yalnızca
/// AKTS yokken karşılaştırmada kullanılır (SÜ-Y Md. 8/3, R8).
/// </summary>
public sealed record KaynakDers(int TranskriptDersiId, string Kod, HarfNotu HarfNotu, decimal? Akts, byte? HaftalikSaat);

/// <summary>
/// Başvurunun bağlı olduğu müfredattaki bölüm dersi (eşleştirmenin hedef tarafı). Ders türü, ortak zorunlu ders
/// istisnası için gereklidir (SÜ-Y Md. 7/1). <see cref="HaftalikSaat"/> teorik + uygulama saatidir; ikisinden biri
/// bilinmiyorsa boştur (R8).
/// </summary>
public sealed record HedefDers(int DersId, string Kod, decimal Akts, DersTuru Tur, int? HaftalikSaat);

/// <summary>Komisyonun bir eşleştirmesi ve kararı. Hedefsiz satır, karşılığı olmayan dersi "Muaf değil" olarak kapatır.</summary>
public sealed record DegerlendirmeSatiri(IReadOnlyList<KaynakDers> Kaynaklar, IReadOnlyList<HedefDers> Hedefler, MuafiyetKarari? Karar);

public enum EslestirmeBicimi
{
    Gecersiz,
    /// <summary>1:1</summary>
    BirBir,
    /// <summary>1:2: bir dersin iki derse sayılması.</summary>
    BirIki,
    /// <summary>N:1: birden fazla dersin bir derse sayılması.</summary>
    CokBir,
    /// <summary>1:0: karşılığı olmayan ders; yalnızca "Muaf değil".</summary>
    BirSifir,
}

public sealed record TamamlamaGirdisi(
    BasvuruDurumu Durum,
    IReadOnlyList<KaynakDers> TalepEdilenDersler,
    IReadOnlyList<DegerlendirmeSatiri> Satirlar,
    decimal ProgramAkts,
    GirisTuru? KayitSekli,
    byte? ElleSinif,
    byte? Yariyil);

/// <summary>
/// "Kararı tamamla" anında saklanacak sonuç (B6 kararı 12). <see cref="MuafiyetSiniri"/> boşsa öğrenci affı istisnası
/// uygulanmıştır. <see cref="SinifElleGirildi"/>: muaf AKTS 120'yi aştığı için sınıfı komisyon belirlemiştir.
/// </summary>
public sealed record IntibakSonucu(decimal MuafAkts, byte Sinif, bool SinifElleGirildi, byte Yariyil, decimal? MuafiyetSiniri);

public sealed record TamamlamaSonucu(IReadOnlyList<string> Engeller, IntibakSonucu? Sonuc)
{
    public bool Tamamlanabilir => Engeller.Count == 0;
}

/// <summary>%50 aşımı önerisinde bir satırın durumu (SÜ-Y Md. 7/4).</summary>
public enum YuzdeElliDurumu
{
    /// <summary>Komisyon nasıl seçerse seçsin sınıra sığar.</summary>
    Kalir,
    /// <summary>İlk sığmayan dersin ve ondan düşük notlu derslerin yeri (K2-b); "Muaf değil" önerilir.</summary>
    MuafDegilOnerilir,
    /// <summary>Sonuç komisyonun seçimine bağlıdır; sebebi <see cref="KomisyonBelirlemeSebebi"/> ile verilir.</summary>
    KomisyonBelirler,
}

/// <summary>Bir satırın neden komisyona bırakıldığı.</summary>
public enum KomisyonBelirlemeSebebi
{
    /// <summary>Kesim grubundaki eşit notlu satırlardan biri (A5); sistem eşitler arasında seçmez.</summary>
    EsitNot,
    /// <summary>Kaynakların hepsi notsuz başarılı (M); sıralamadaki yeri komisyonca belirlenir (K1-c).</summary>
    MNotu,
    /// <summary>Harf notlu satır; sığıp sığmaması M satırlarının nereye konacağına bağlıdır.</summary>
    MSatirlarininYerineBagli,
}

/// <summary>Önerideki bir satır. <see cref="SatirNo"/>, satırın <see cref="TamamlamaGirdisi.Satirlar"/> içindeki sırasıdır (0'dan).</summary>
public sealed record YuzdeElliSatirOnerisi(int SatirNo, YuzdeElliDurumu Durum, KomisyonBelirlemeSebebi? Sebep);

/// <summary>
/// %50 sınırı aşıldığında en yüksek nottan başlayarak muaf olunacak derslerin belirlenmesine yönelik öneri (SÜ-Y Md. 7/4,
/// U5). Yalnızca muaf kararlı satırları içerir; kendiliğinden uygulanmaz ve saklanmaz. <see cref="EsitNotKapasitesi"/>,
/// eşit notlu kesim grubundan en fazla kaç AKTS'nin kalabileceğidir (M satırları kalırsa onların AKTS'si kadar azalır).
/// </summary>
public sealed record YuzdeElliOnerisi(decimal Sinir, decimal MuafAkts, IReadOnlyList<YuzdeElliSatirOnerisi> Satirlar,
    decimal? EsitNotKapasitesi);

/// <summary>
/// Komisyon değerlendirmesinin deterministik kuralları (Yönerge Md. 12–14, 28; onaylı B6 kararları). Veritabanına bağlı
/// değildir; karar vermez, yalnızca denetler, hesaplar ve öneri üretir. Hedef dersin başvurunun müfredatına ait olduğu
/// denetimi veritabanı gerektirdiğinden burada yoktur.
/// </summary>
public static class IntibakKurallari
{
    /// <summary>Md. 14: 0–40 AKTS 1. sınıf, 41–80 2. sınıf, 81–120 3. sınıf. Ondalık değer yuvarlanmaz (40,5 → 2. sınıf).</summary>
    public const decimal BirinciSinifEnCok = 40m;
    public const decimal IkinciSinifEnCok = 80m;
    public const decimal UcuncuSinifEnCok = 120m;

    /// <summary>Md. 13: 1:2, bir dersin iki derse sayılması; daha fazlası yok.</summary>
    public const int EnFazlaHedef = 2;

    /// <summary>
    /// SÜ Muafiyet ve İntibak Yönergesi 2026-19 Md. 8/3: kaynak dersin AKTS'si hedef dersten en fazla 1 AKTS eksik olabilir.
    /// Yalnızca 1:1'de uygulanır; N:1'de Md. 8/4 gereği toplam hedefe eşit veya yüksek olmalıdır. 1:2'deki hesap yönergede
    /// tanımlı olmadığından (B6-kararlar A1) toleranssız kalır.
    /// </summary>
    public const decimal AktsToleransi = 1m;

    public const byte EnAzSinif = 1;
    public const byte EnFazlaSinif = MufredatKurallari.EnFazlaYariyil / 2;

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private static string Sayi(decimal d) => d.ToString("0.##", Tr);

    // ---- Eşleştirme ----

    public static EslestirmeBicimi Bicim(DegerlendirmeSatiri satir) => (satir.Kaynaklar.Count, satir.Hedefler.Count) switch
    {
        (1, 1) => EslestirmeBicimi.BirBir,
        (1, EnFazlaHedef) => EslestirmeBicimi.BirIki,
        ( >= 2, 1) => EslestirmeBicimi.CokBir,
        (1, 0) => EslestirmeBicimi.BirSifir,
        _ => EslestirmeBicimi.Gecersiz,
    };

    /// <summary>Kararın satırın biçimine uyup uymadığı: karşılığı olmayan ders yalnızca "Muaf değil" olabilir.</summary>
    public static bool KararIzinliMi(EslestirmeBicimi bicim, MuafiyetKarari karar) => bicim switch
    {
        EslestirmeBicimi.Gecersiz => false,
        EslestirmeBicimi.BirSifir => karar == MuafiyetKarari.MuafDegil,
        _ => Enum.IsDefined(karar),
    };

    /// <summary>
    /// Kararın ekranda ve çıktılarda görünen adı; bütün görünen adlar yalnızca buradan alınır. AA–CC kendi adıyla,
    /// <see cref="MuafiyetKarari.M"/> "M" (SÜ-Y Md. 8/8), <see cref="MuafiyetKarari.MuafDegil"/> "Muaf değil". "M" yanına
    /// açıklama yazılıp yazılmayacağı A6 kararına bağlıdır; burada eklenmez.
    /// </summary>
    public static string KararAdi(MuafiyetKarari karar) => karar switch
    {
        MuafiyetKarari.AA => "AA",
        MuafiyetKarari.BA => "BA",
        MuafiyetKarari.BB => "BB",
        MuafiyetKarari.CB => "CB",
        MuafiyetKarari.CC => "CC",
        MuafiyetKarari.M => "M",
        MuafiyetKarari.MuafDegil => "Muaf değil",
        _ => throw new ArgumentOutOfRangeException(nameof(karar), karar, "Tanımsız muafiyet kararı."),
    };

    /// <summary>DC, FF ve F CC'nin altındadır; notsuz başarılı karşılaştırılmaz.</summary>
    public static bool CcAltindaMi(HarfNotu not) => not is HarfNotu.DC or HarfNotu.FF or HarfNotu.F;

    /// <summary>
    /// Bütün hedefler ortak zorunlu ders mi (SÜ-Y Md. 7/1)? Hedefsiz satırda <c>false</c>; istisna yalnızca hedefi olan
    /// satıra uygulanır.
    /// </summary>
    public static bool HepsiOrtakZorunluMu(IReadOnlyCollection<HedefDers> hedefler) =>
        hedefler.Count > 0 && hedefler.All(h => h.Tur == DersTuru.OrtakZorunlu);

    /// <summary>
    /// Ön kontrol uyarıları (Md. 13); yalnızca sorun varsa döner ve engellemez. Hedefli geçerli satırlarda üretilir:
    /// not CC altında, kaynak AKTS'si hedeften az. 1:1'de <see cref="AktsToleransi"/> kadar eksik uyarı üretmez
    /// (SÜ-Y Md. 8/3); 1:2 ve N:1'de tolerans yoktur. Kaynakların hepsi AKTS'sizse AKTS yerine haftalık ders saati
    /// karşılaştırılır (R8; tolerans yok); AKTS'li ve AKTS'siz kaynak birlikteyse karşılaştırılamaz (A11); AKTS de saat de
    /// yoksa veya bölüm dersinin saati eksikse uyarı verilir. Bütün hedefler ortak zorunluysa AKTS ve saat uyarıları
    /// üretilmez, CC uyarısı sürer (SÜ-Y Md. 7/1).
    /// </summary>
    public static IReadOnlyList<string> Uyarilar(DegerlendirmeSatiri satir)
    {
        var bicim = Bicim(satir);
        if (bicim is EslestirmeBicimi.Gecersiz or EslestirmeBicimi.BirSifir) return [];

        var uyarilar = new List<string>();
        foreach (var k in satir.Kaynaklar.Where(k => CcAltindaMi(k.HarfNotu)))
        {
            uyarilar.Add($"{k.Kod}: not {k.HarfNotu}, CC altında");
        }

        // SÜ-Y Md. 7/1: ortak zorunlu derslerde AKTS'ye bakılmaz. Yalnızca bütün hedefler ortak zorunluysa uygulanır;
        // karışık hedefte AKTS kontrolü sürer. CC koşulu bu maddeyle kalkmaz (yukarıda her durumda denetlenir).
        if (HepsiOrtakZorunluMu(satir.Hedefler)) return uyarilar;

        // R8 (SÜ-Y Md. 8/3): AKTS'si olmayan kaynakta haftalık ders saati kullanılır; ikisi de yoksa karşılaştırılamaz.
        var aktssiz = satir.Kaynaklar.Where(k => k.Akts is null).ToList();
        foreach (var k in aktssiz.Where(k => k.HaftalikSaat is null))
        {
            uyarilar.Add($"{k.Kod}: transkriptte AKTS ve haftalık saat yok");
        }

        if (aktssiz.Count > 0 && aktssiz.Count < satir.Kaynaklar.Count)
        {
            // A11 (açık konu): N:1'de AKTS'li ve AKTS'siz kaynaklar birlikte; AKTS ile saat toplanmaz, komisyon değerlendirir.
            uyarilar.Add("AKTS'si olan ve olmayan dersler birlikte eşleştirildi; AKTS ve haftalık saat birlikte karşılaştırılamaz");
        }
        else if (aktssiz.Count > 0)
        {
            // Bütün kaynaklar AKTS'siz: saat toplamı ≥ hedef saat toplamı (teorik + uygulama); tolerans yok.
            var saatiEksikHedefler = satir.Hedefler.Where(h => h.HaftalikSaat is null).ToList();
            foreach (var h in saatiEksikHedefler)
            {
                uyarilar.Add($"{h.Kod}: bölüm dersinin teorik veya uygulama saati eksik; haftalık saat karşılaştırılamaz");
            }
            if (aktssiz.All(k => k.HaftalikSaat is not null) && saatiEksikHedefler.Count == 0)
            {
                var kaynakSaat = satir.Kaynaklar.Sum(k => (int)k.HaftalikSaat!.Value);
                var hedefSaat = satir.Hedefler.Sum(h => h.HaftalikSaat!.Value);
                if (hedefSaat > kaynakSaat)
                {
                    uyarilar.Add(satir.Kaynaklar.Count == 1
                        ? $"Haftalık saat farkı {hedefSaat - kaynakSaat}"
                        : $"Haftalık saat toplamı {kaynakSaat}, hedef {hedefSaat}");
                }
            }
        }
        else
        {
            var kaynak = satir.Kaynaklar.Sum(k => k.Akts!.Value);
            var hedef = satir.Hedefler.Sum(h => h.Akts);
            var izinliEksik = bicim == EslestirmeBicimi.BirBir ? AktsToleransi : 0m;
            if (hedef - kaynak > izinliEksik)
            {
                uyarilar.Add(satir.Kaynaklar.Count == 1
                    ? $"AKTS farkı {Sayi(hedef - kaynak)}"
                    : $"AKTS toplamı {Sayi(kaynak)}, hedef {Sayi(hedef)}");
            }
        }

        return uyarilar;
    }

    /// <summary>
    /// Not önerisi (Md. 14): yalnızca karar boşken, uyarı yokken ve hedefli geçerli satırda. Kaynakların en yüksek harf
    /// notu önerilir (tek kaynakta o dersin notu); kaynakların hepsi notsuz başarılıysa (M) harf notu (SÜ-Y Md. 8/8). Öneri
    /// kendiliğinden uygulanmaz.
    /// </summary>
    public static MuafiyetKarari? NotOnerisi(DegerlendirmeSatiri satir)
    {
        if (satir.Karar is not null) return null;
        if (Bicim(satir) is EslestirmeBicimi.Gecersiz or EslestirmeBicimi.BirSifir) return null;
        if (Uyarilar(satir).Count > 0) return null;

        var harfli = satir.Kaynaklar.Where(k => k.HarfNotu != HarfNotu.NotsuzBasarili).ToList();
        if (harfli.Count == 0) return MuafiyetKarari.M;

        // HarfNotu'nda küçük değer daha yüksek nottur (AA = 1). CC altı notlar uyarı ürettiği için buraya gelmez.
        return harfli.Min(k => k.HarfNotu) switch
        {
            HarfNotu.AA => MuafiyetKarari.AA,
            HarfNotu.BA => MuafiyetKarari.BA,
            HarfNotu.BB => MuafiyetKarari.BB,
            HarfNotu.CB => MuafiyetKarari.CB,
            HarfNotu.CC => MuafiyetKarari.CC,
            var n => throw new InvalidOperationException($"{n} notu için öneri yapılmaz."),
        };
    }

    // ---- AKTS, sınır ve sınıf ----

    /// <summary>Muaf sayılan AKTS: kararı verilmiş ve "Muaf değil" olmayan satırlarda bölüm derslerinin AKTS toplamı.</summary>
    public static decimal MuafAkts(IEnumerable<DegerlendirmeSatiri> satirlar) => satirlar.Where(MuafSayilir).Sum(SatirAkts);

    /// <summary>Satır muaf AKTS'ye katılır mı: kararı verilmiş ve "Muaf değil" değil. %50 önerisi de aynı kümeyi kullanır.</summary>
    private static bool MuafSayilir(DegerlendirmeSatiri s) => s.Karar is { } k && k != MuafiyetKarari.MuafDegil;

    /// <summary>Satırın muaf AKTS'ye katkısı: bölüm derslerinin AKTS toplamı (1:2'de iki hedef, tek parça).</summary>
    private static decimal SatirAkts(DegerlendirmeSatiri s) => s.Hedefler.Sum(h => h.Akts);

    /// <summary>%50 sınırı aşılıyor mu; sınır yoksa (öğrenci affı) aşılmaz. <see cref="Tamamla"/> ve öneri ortak kullanır.</summary>
    private static bool SinirAsiliyor(decimal? sinir, decimal muafAkts) => sinir is { } s && muafAkts > s;

    /// <summary>Md. 14: program AKTS'sinin %50'si; öğrenci affıyla gelenlerde sınır yoktur (null).</summary>
    public static decimal? MuafiyetSiniri(decimal programAkts, GirisTuru kayitSekli)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(programAkts);
        return kayitSekli == GirisTuru.Af ? null : programAkts / 2;
    }

    /// <summary>
    /// %50 aşımında öneri (SÜ-Y Md. 7/4; R5). Sınır aşılmamışsa, öğrenci affıyla gelende veya kayıt şekli bilinmiyorsa
    /// <c>null</c>. Öneri yalnızca bilgidir; <see cref="Tamamla"/>'daki %50 engeli tek yetkilidir.
    /// </summary>
    /// <remarks>
    /// Kurallar (kullanıcı kararları, 10.11.2026):
    /// <list type="bullet">
    /// <item>Birim eşleştirme satırıdır, bölünmez; AKTS'si <see cref="MuafAkts"/> ile aynıdır. Yalnızca muaf sayılan satırlar girer.</item>
    /// <item>Sıralama kaynak notuyla yapılır (karar notuyla değil): harf notlu kaynakların en yükseği (N:1'de de); kaynakların
    /// hepsi notsuz başarılıysa satır M kümesindedir.</item>
    /// <item>K1-c: M satırları sıraya yerleştirilmez, hep komisyona bırakılır. Harf notlu bir grup, M satırlarının hepsi
    /// önünde olsa da sığıyorsa "Kalır"; yalnızca M'siz sığıyorsa "M satırlarının yerine bağlı".</item>
    /// <item>K2-b: M'siz de sığmayan ilk not grubunda durulur; ondan düşük notlu bütün satırlara "Muaf değil" önerilir.</item>
    /// <item>A5: kesim grubunda birden çok satır varsa kalan kapasiteye sığabilenler komisyona bırakılır (eşit not);
    /// tek başına bile sığmayanlara "Muaf değil" önerilir.</item>
    /// </list>
    /// </remarks>
    public static YuzdeElliOnerisi? YuzdeElliOnerisiUret(TamamlamaGirdisi g)
    {
        // Tamamla ile aynı koşul: kayıt şekli bilinmiyorsa af istisnası tahmin edilmez; sınır yoksa veya aşılmıyorsa öneri yok.
        if (g.KayitSekli is not { } kayitSekli) return null;
        var sinir = MuafiyetSiniri(g.ProgramAkts, kayitSekli);
        var muaf = MuafAkts(g.Satirlar);
        if (!SinirAsiliyor(sinir, muaf)) return null;
        var s = sinir!.Value;

        var adaylar = g.Satirlar.Select((satir, no) => (Satir: satir, No: no)).Where(x => MuafSayilir(x.Satir))
            .Select(x => (x.No, Akts: SatirAkts(x.Satir), Not: SiralamaNotu(x.Satir))).ToList();

        var durumlar = new Dictionary<int, (YuzdeElliDurumu, KomisyonBelirlemeSebebi?)>();
        foreach (var a in adaylar.Where(a => a.Not is null))
        {
            durumlar[a.No] = (YuzdeElliDurumu.KomisyonBelirler, KomisyonBelirlemeSebebi.MNotu);
        }
        var mAkts = adaylar.Where(a => a.Not is null).Sum(a => a.Akts);

        decimal birikim = 0;    // M'siz, sığan not gruplarının toplamı
        var kesildi = false;
        decimal? esitKapasite = null;
        foreach (var grup in adaylar.Where(a => a.Not is not null).GroupBy(a => a.Not!.Value).OrderBy(x => x.Key))
        {
            var grupAkts = grup.Sum(a => a.Akts);
            if (kesildi)
            {
                // K2-b: kesimden sonraki düşük notlu gruplar alınmaz.
                foreach (var a in grup) durumlar[a.No] = (YuzdeElliDurumu.MuafDegilOnerilir, null);
            }
            else if (birikim + grupAkts <= s)
            {
                // M'siz sığıyor; M satırlarının hepsi önde olsa da sığıyorsa kesin kalır.
                birikim += grupAkts;
                var durum = birikim + mAkts <= s
                    ? (YuzdeElliDurumu.Kalir, (KomisyonBelirlemeSebebi?)null)
                    : (YuzdeElliDurumu.KomisyonBelirler, KomisyonBelirlemeSebebi.MSatirlarininYerineBagli);
                foreach (var a in grup) durumlar[a.No] = durum;
            }
            else
            {
                // İlk sığmayan grup (kesim). Tek satırsa çıkar; eşit notluysa sığabilenler komisyona bırakılır.
                kesildi = true;
                var kapasite = s - birikim;
                var sigabilenler = grup.Count() > 1 ? grup.Where(a => a.Akts <= kapasite).Select(a => a.No).ToHashSet() : [];
                foreach (var a in grup)
                {
                    durumlar[a.No] = sigabilenler.Contains(a.No)
                        ? (YuzdeElliDurumu.KomisyonBelirler, KomisyonBelirlemeSebebi.EsitNot)
                        : (YuzdeElliDurumu.MuafDegilOnerilir, null);
                }
                if (sigabilenler.Count > 0) esitKapasite = kapasite;
            }
        }

        var satirlar = adaylar.Select(a => new YuzdeElliSatirOnerisi(a.No, durumlar[a.No].Item1, durumlar[a.No].Item2)).ToList();
        return new YuzdeElliOnerisi(s, muaf, satirlar, esitKapasite);
    }

    /// <summary>
    /// Satırın sıralama notu: harf notlu kaynakların en yükseği (HarfNotu'nda küçük değer yüksek nottur; N:1'de
    /// <see cref="NotOnerisi"/> ile aynı kural). Kaynakların hepsi notsuz başarılıysa <c>null</c>: satır M kümesindedir.
    /// </summary>
    private static HarfNotu? SiralamaNotu(DegerlendirmeSatiri satir)
    {
        var harfli = satir.Kaynaklar.Where(k => k.HarfNotu != HarfNotu.NotsuzBasarili).ToList();
        return harfli.Count == 0 ? null : harfli.Min(k => k.HarfNotu);
    }

    /// <summary>Muaf AKTS'den intibak sınıfı; 120'yi aşarsa tablo dışıdır (null) ve sınıfı komisyon belirler.</summary>
    public static byte? HesaplananSinif(decimal muafAkts)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(muafAkts);
        return muafAkts switch
        {
            <= BirinciSinifEnCok => 1,
            <= IkinciSinifEnCok => 2,
            <= UcuncuSinifEnCok => 3,
            _ => null,
        };
    }

    public static bool SinifGecerliMi(byte sinif) => sinif is >= EnAzSinif and <= EnFazlaSinif;

    /// <summary>
    /// Sınıfın iki yarıyılı (1. sınıf: 1 ve 2, ... 4. sınıf: 7 ve 8). Yapısal ilişkidir; öğrencinin yarıyılını sistem
    /// belirlemez, komisyon bu ikisinden birini seçer.
    /// </summary>
    public static (byte Guz, byte Bahar) SinifinYariyillari(byte sinif)
    {
        if (!SinifGecerliMi(sinif)) throw new ArgumentOutOfRangeException(nameof(sinif));
        return ((byte)(sinif * 2 - 1), (byte)(sinif * 2));
    }

    /// <summary>
    /// SÜ-Y Md. 8/1: muafiyet için kaynak dersin harf notu en az CC olmalıdır; N:1'de her kaynak ayrı ayrı denetlenir.
    /// Notsuz başarılı ders koşulu sağlar (Md. 8/8). Sağlanmıyorsa satıra yalnızca "Muaf değil" verilebilir.
    /// </summary>
    public static bool CcKosuluSaglaniyorMu(DegerlendirmeSatiri satir) => !satir.Kaynaklar.Any(k => CcAltindaMi(k.HarfNotu));

    // ---- Kararı tamamla ----

    private static string Etiket(DegerlendirmeSatiri s) =>
        $"{string.Join(" + ", s.Kaynaklar.Select(k => k.Kod))} → " +
        (s.Hedefler.Count == 0 ? "karşılığı yok" : string.Join(" + ", s.Hedefler.Select(h => h.Kod)));

    /// <summary>
    /// "Kararı tamamla" denetimi (Md. 14; B6 kararları 4, 9–12). Bütün engeller birlikte döner; engel yoksa saklanacak sonuç
    /// da döner. Başarılı tamamlamadan sonra başvuru "Karar hazır" olur.
    /// </summary>
    public static TamamlamaSonucu Tamamla(TamamlamaGirdisi g)
    {
        var engeller = new List<string>();

        if (!TamamlanabilirMi(g.Durum)) engeller.Add("Karar yalnızca “İnceleniyor” durumundaki başvuruda tamamlanır.");

        // Talep edilen her ders tam olarak bir satırda; kaynak yalnızca talep edilen ders, hedef yalnızca bir satırda.
        var kaynakKullanimi = g.Satirlar.SelectMany(s => s.Kaynaklar).GroupBy(k => k.TranskriptDersiId)
            .ToDictionary(x => x.Key, x => x.Count());
        var talepIdleri = g.TalepEdilenDersler.Select(t => t.TranskriptDersiId).ToHashSet();

        if (g.TalepEdilenDersler.Count == 0) engeller.Add("Muafiyet talep edilen ders yok.");
        foreach (var t in g.TalepEdilenDersler)
        {
            if (!kaynakKullanimi.TryGetValue(t.TranskriptDersiId, out var n))
            {
                engeller.Add($"{t.Kod}: eşleştirilmedi ve “Muaf değil” olarak kapatılmadı.");
            }
            else if (n > 1)
            {
                engeller.Add($"{t.Kod}: birden fazla eşleştirmede kullanılmış.");
            }
        }
        foreach (var k in g.Satirlar.SelectMany(s => s.Kaynaklar).Where(k => !talepIdleri.Contains(k.TranskriptDersiId))
                     .DistinctBy(k => k.TranskriptDersiId))
        {
            engeller.Add($"{k.Kod}: öğrencinin muafiyet talep ettiği dersler arasında değil.");
        }
        foreach (var h in g.Satirlar.SelectMany(s => s.Hedefler).GroupBy(h => h.DersId).Where(x => x.Count() > 1))
        {
            engeller.Add($"{h.First().Kod}: bölüm dersi birden fazla eşleştirmede kullanılmış.");
        }

        foreach (var s in g.Satirlar)
        {
            var bicim = Bicim(s);
            if (bicim == EslestirmeBicimi.Gecersiz)
            {
                engeller.Add($"{Etiket(s)}: geçersiz eşleştirme ({s.Kaynaklar.Count} ders → {s.Hedefler.Count} ders); " +
                             "yalnızca 1:1, 1:2, N:1 ve karşılığı olmayan ders (1:0) kabul edilir.");
            }
            else if (s.Karar is not { } karar)
            {
                engeller.Add($"{Etiket(s)}: karar verilmemiş.");
            }
            else if (!KararIzinliMi(bicim, karar))
            {
                engeller.Add($"{Etiket(s)}: karşılığı olmayan ders yalnızca “Muaf değil” olarak kapatılır.");
            }
            else if (karar != MuafiyetKarari.MuafDegil && !CcKosuluSaglaniyorMu(s))
            {
                var dusuk = string.Join(", ", s.Kaynaklar.Where(k => CcAltindaMi(k.HarfNotu)).Select(k => $"{k.Kod} ({k.HarfNotu})"));
                engeller.Add($"{Etiket(s)}: {dusuk} CC altında; yalnızca “Muaf değil” kararı verilebilir (SÜ-Y Md. 8/1).");
            }
        }

        var muaf = MuafAkts(g.Satirlar);

        // %50 sınırı: kayıt şekli bilinmiyorsa af istisnası tahmin edilmez, tamamlanmaz.
        decimal? sinir = null;
        if (g.KayitSekli is not { } kayitSekli)
        {
            engeller.Add("Kayıt şekli bilinmiyor; öğrenci affı istisnası ve %50 sınırı belirlenemez.");
        }
        else
        {
            sinir = MuafiyetSiniri(g.ProgramAkts, kayitSekli);
            if (SinirAsiliyor(sinir, muaf))
            {
                engeller.Add($"Muaf AKTS ({Sayi(muaf)}) program AKTS'sinin %50'sini ({Sayi(sinir!.Value)}) aşıyor.");
            }
        }

        // Sınıf: 120'ye kadar hesaplanır; aşarsa komisyon 1–4 arasında elle belirler.
        byte? sinif = null;
        var hesaplanan = HesaplananSinif(muaf);
        if (hesaplanan is not null)
        {
            if (g.ElleSinif is not null)
            {
                engeller.Add($"Muaf AKTS {Sayi(UcuncuSinifEnCok)}'yi aşmadığı için sınıf hesaplanır ({hesaplanan}. sınıf); elle sınıf girilmez.");
            }
            else
            {
                sinif = hesaplanan;
            }
        }
        else if (g.ElleSinif is not { } elle)
        {
            engeller.Add($"Muaf AKTS {Sayi(UcuncuSinifEnCok)}'yi aştığı için intibak sınıfını komisyon belirlemeli ({EnAzSinif}–{EnFazlaSinif}).");
        }
        else if (!SinifGecerliMi(elle))
        {
            engeller.Add($"Sınıf {EnAzSinif} ile {EnFazlaSinif} arasında olmalı.");
        }
        else
        {
            sinif = elle;
        }

        // Yarıyıl: komisyon sınıfın iki yarıyılından birini seçer; sistem seçmez.
        if (sinif is { } sn)
        {
            var (guz, bahar) = SinifinYariyillari(sn);
            if (g.Yariyil is not { } y)
            {
                engeller.Add($"İntibak yarıyılı seçilmemiş ({sn}. sınıf: {guz} veya {bahar}. yarıyıl).");
            }
            else if (y != guz && y != bahar)
            {
                engeller.Add($"{y}. yarıyıl {sn}. sınıfa ait değil ({guz} veya {bahar}. yarıyıl).");
            }
        }

        return engeller.Count > 0
            ? new TamamlamaSonucu(engeller, null)
            : new TamamlamaSonucu(engeller, new IntibakSonucu(muaf, sinif!.Value, hesaplanan is null, g.Yariyil!.Value, sinir));
    }

    // ---- Durum geçişleri (Md. 12, 14) ----

    /// <summary>Komisyon eşleştirme ve karar işlemlerini yalnızca "Yeni" ve "İnceleniyor" başvuruda yapar.</summary>
    public static bool DegerlendirilebilirMi(BasvuruDurumu durum) => durum is BasvuruDurumu.Yeni or BasvuruDurumu.Inceleniyor;

    /// <summary>Bir üyenin işleminden sonraki durum: ilk işlemle "Yeni" → "İnceleniyor".</summary>
    public static BasvuruDurumu IslemSonrasiDurum(BasvuruDurumu durum) => DegerlendirilebilirMi(durum)
        ? BasvuruDurumu.Inceleniyor
        : throw new InvalidOperationException($"{durum} durumundaki başvuruda değerlendirme işlemi yapılmaz.");

    /// <summary>"Karar hazır"a yalnızca "İnceleniyor"dan ve <see cref="Tamamla"/> engelsizken geçilir.</summary>
    public static bool TamamlanabilirMi(BasvuruDurumu durum) => durum == BasvuruDurumu.Inceleniyor;

    /// <summary>Karar, üst yazıya eklenmeden ("Karar hazır" iken) yeniden açılır; başvuru "İnceleniyor"a döner.</summary>
    public static bool YenidenAcilabilirMi(BasvuruDurumu durum) => durum == BasvuruDurumu.KararHazir;
}
