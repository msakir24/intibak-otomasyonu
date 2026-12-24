using System.Data;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.Obis;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>
/// Öğrencinin yaz okulu başvurusu ve ders kartları (Yönerge Md. 17). Kayda erişim yetkisi çağıran uç noktada
/// <c>IAuthorizationService</c> ile denetlenir; burada durum, adım ve içerik kuralları uygulanır. İşlemler hata listesi
/// döner; boş liste başarıdır.
/// </summary>
public sealed class YazOkuluBasvuruServisi(IntibakDbContext db, YazOkuluModulu modul, YazOkuluKuralAyarlari ayar, OsymTabanPuanServisi puanlar,
    BelgeServisi belgeler, IDenetimKaydi denetim, TimeProvider zaman, IOgrenciBilgiKaynagi? bilgiKaynagi = null)
{
    public const string TaslakDegil = "Gönderilmiş başvuru değiştirilemez veya silinemez.";
    public const string Cakisma = "Başvurunuz bu sırada başka bir pencerede değiştirildi. Sayfayı yenileyip yeniden deneyin.";

    private const int NumaraDenemeSayisi = 5;
    private static readonly TimeSpan GanoZamanAsimi = TimeSpan.FromSeconds(5);

    private readonly IntibakDbContext _db = modul.Baglam(db);

    public Task<YazOkuluDonemi?> AcikDonemAsync(CancellationToken iptal = default) =>
        _db.YazOkuluDonemleri.AsNoTracking().SingleOrDefaultAsync(d => d.Acik, iptal);

    /// <summary>Öğrencinin bütün yaz dönemlerindeki başvuruları, en yenisi önce; sorgu kendi kimliğiyle sınırlıdır.</summary>
    public Task<List<YazOkuluBasvurusu>> OgrencininBasvurulariAsync(string kullaniciId, CancellationToken iptal = default) =>
        _db.YazOkuluBasvurulari.AsNoTracking().Include(b => b.Donem).Include(b => b.Kartlar)
            .Where(b => b.OgrenciKullaniciId == kullaniciId).OrderByDescending(b => b.Donem.Yil).ToListAsync(iptal);

    /// <summary>Kartları ve belgeleriyle başvuru. Çağıran, kullanıcının bu kayda erişimini ayrıca denetlemelidir.</summary>
    public Task<YazOkuluBasvurusu?> GetirAsync(int id, CancellationToken iptal = default) =>
        AyrintiSorgusu(_db).SingleOrDefaultAsync(b => b.Id == id, iptal);

    public static IQueryable<YazOkuluBasvurusu> AyrintiSorgusu(IntibakDbContext db) =>
        db.YazOkuluBasvurulari.Include(b => b.Donem).Include(b => b.Ogrenci).Include(b => b.Belgeler)
            .Include(b => b.Kartlar.OrderBy(k => k.Sira)).ThenInclude(k => k.OsymProgramPuani)
            .AsSplitQuery();

    /// <summary>Açık dönemde öğrencinin taslağını açar; o dönemde başvurusu varsa onu döner (dönemde bir başvuru).</summary>
    public async Task<(YazOkuluBasvurusu? Basvuru, string? Hata)> TaslakAcAsync(string kullaniciId, CancellationToken iptal = default)
    {
        if (await AcikDonemAsync(iptal) is not { } donem) return (null, "Yaz okulu başvuru dönemi şu an açık değil.");
        if (await DonemdekiAsync(kullaniciId, donem.Id, iptal) is { } mevcut) return (mevcut, null);
        if (await _db.Mufredatlar.Where(m => m.Gecerli).Select(m => (int?)m.Id).SingleOrDefaultAsync(iptal) is not { } mufredatId)
            return (null, "Bölümün geçerli müfredatı tanımlanmadığı için başvuru açılamıyor.");

        for (var deneme = 1; ; deneme++)
        {
            var simdi = zaman.GetUtcNow().UtcDateTime;
            var basvuru = new YazOkuluBasvurusu
            {
                BasvuruNo = YazOkuluFormKurallari.BasvuruNo(donem.Yil, await SonrakiSiraAsync(donem.Yil, iptal)),
                OgrenciKullaniciId = kullaniciId,
                YazOkuluDonemiId = donem.Id,
                MufredatId = mufredatId,
                OlusturulmaZamani = simdi,
                GuncellenmeZamani = simdi,
            };
            await ProfilVePuanlariYenileAsync(basvuru, iptal);
            _db.YazOkuluBasvurulari.Add(basvuru);
            try
            {
                await _db.SaveChangesAsync(iptal);
                return (await GetirAsync(basvuru.Id, iptal), null);
            }
            catch (DbUpdateException hata) when (SqlHatasi.BenzersizlikMi(hata))
            {
                _db.Entry(basvuru).State = EntityState.Detached;
                // Aynı anda açılan ikinci taslak: ilk açılan kullanılır.
                if (await DonemdekiAsync(kullaniciId, donem.Id, iptal) is { } onceki) return (onceki, null);
                if (deneme == NumaraDenemeSayisi) throw;
            }
        }
    }

    /// <summary>1. adım.</summary>
    public async Task<IReadOnlyList<string>> GenelBilgileriKaydetAsync(YazOkuluBasvurusu b, GenelBilgiGirdisi g, CancellationToken iptal = default)
    {
        if (b.Durum != YazOkuluBasvuruDurumu.Taslak) return [TaslakDegil];
        if (YazOkuluFormKurallari.DonemEngeli(b.Donem) is { } engel) return [engel];
        var hatalar = YazOkuluFormKurallari.GenelBilgiHatalari(g);
        if (hatalar.Count > 0) return hatalar;

        var stajVar = g.StajDurumu == StajDurumu.Var;
        b.StajDurumu = g.StajDurumu;
        b.StajBaslangic = stajVar ? g.StajBaslangic : null;
        b.StajBitis = stajVar ? g.StajBitis : null;
        b.MezuniyetBeyani = g.MezuniyetBeyani;
        b.OncekiYazOkuluKredi = g.OncekiYazOkuluKredi;
        b.OncekiYazOkuluAkts = g.OncekiYazOkuluAkts;
        b.SuYazOkuluKredi = g.SuYazOkuluKredi;
        b.SuYazOkuluAkts = g.SuYazOkuluAkts;
        await ProfilVePuanlariYenileAsync(b, iptal);
        return await KaydetAsync(b, iptal);
    }

    /// <summary>
    /// 2. adım: kart ekler (<paramref name="kartId"/> null) veya değiştirir. Bölüm dersinin ve seçilen programın bilgileri
    /// istekten değil veritabanından kopyalanır. Ön kontrollerdeki uyuşmazlık kaydı engellemez.
    /// </summary>
    public async Task<IReadOnlyList<string>> KartKaydetAsync(YazOkuluBasvurusu b, int? kartId, KartGirdisi g, CancellationToken iptal = default)
    {
        if (b.Durum != YazOkuluBasvuruDurumu.Taslak) return [TaslakDegil];
        if (YazOkuluFormKurallari.DonemEngeli(b.Donem) is { } engel) return [engel];
        if (!YazOkuluFormKurallari.GenelBilgilerTamamMi(b)) return ["Önce 1. adımdaki genel bilgileri tamamlayın."];
        var kart = kartId is null ? null : b.Kartlar.SingleOrDefault(k => k.Id == kartId);
        if (kartId is not null && kart is null) return ["Ders kartı bulunamadı."];
        if (kart is null && !YazOkuluFormKurallari.KartEklenebilirMi(b.Kartlar.Count, b.MezuniyetBeyani, ayar))
            return [$"En fazla {ayar.DonemSiniri(b.MezuniyetBeyani).Ders} ders seçebilirsiniz; yeni ders eklenemez."];

        var hatalar = YazOkuluFormKurallari.KartHatalari(g).ToList();
        if (b.Kartlar.Any(k => k != kart && k.DersId == g.DersId)) hatalar.Add("Bu bölüm dersi için zaten bir kart var.");
        var ders = await _db.Dersler.AsNoTracking().SingleOrDefaultAsync(d => d.Id == g.DersId && d.MufredatId == b.MufredatId, iptal);
        if (ders is null) hatalar.Add("Bölüm dersini müfredattan seçin.");
        if (g.KarsiOgretimDiliId is { } dilId && !await _db.OgretimDilleri.AnyAsync(d => d.Id == dilId, iptal)) hatalar.Add("Öğretim dilini listeden seçin.");
        if (g.IcerikBelgeId is { } belgeId && !b.Belgeler.Any(d => d.Id == belgeId && d.Tur == BelgeTuru.DersIcerigi))
            hatalar.Add("İçerik belgesini yüklediğiniz ders içerikleri arasından seçin.");

        OsymProgramPuani? program = null;
        if (g.OsymProgramPuaniId is { } programId)
        {
            // Kartın kayıtlı seçimi, tablo sonradan değiştirilmiş olsa da geçerli kalır; yeni seçim etkin tablodan olmalıdır.
            var kayitliSecim = kart?.OsymProgramPuaniId == programId;
            var sinav = b.PuanSinavi;
            program = await _db.OsymProgramPuanlari.SingleOrDefaultAsync(p => p.Id == programId
                && (kayitliSecim || (p.Tablo.Etkin && p.Tablo.Sinav == sinav)), iptal);
            if (program is null) hatalar.Add("Karşı programı listeden seçin.");
        }
        if (hatalar.Count > 0) return hatalar;

        if (kart is null)
        {
            kart = new YazOkuluDersKarti
            {
                Sira = b.Kartlar.Select(k => k.Sira).DefaultIfEmpty(0).Max() + 1,
                DersKodu = "", DersAdi = "", KarsiUniversite = "", KarsiProgram = "", KarsiDersKodu = "", KarsiDersAdi = "",
            };
            b.Kartlar.Add(kart);
        }
        KartiDoldur(kart, g, ders!, program);
        await ProfilVePuanlariYenileAsync(b, iptal);
        return await KaydetAsync(b, iptal);
    }

    /// <summary>Girdiyi karta yazar. Puan alanları ayrıca hesaplanır; istekten gelmez.</summary>
    public static void KartiDoldur(YazOkuluDersKarti kart, KartGirdisi g, Ders ders, OsymProgramPuani? program)
    {
        kart.DersId = ders.Id;
        kart.DersKodu = ders.Kod;
        kart.DersAdi = ders.Ad;
        kart.DersKredisi = ders.Kredi;
        kart.DersAktsi = ders.Akts;
        kart.DersOgretimDiliId = ders.OgretimDiliId;
        kart.DersYariyili = ders.Yariyil;
        kart.DersDurumu = g.DersDurumu;
        kart.MevcutNot = g.MevcutNot;

        kart.OsymProgramPuani = program;
        kart.OsymProgramPuaniId = program?.Id;
        kart.OgrenciBeyani = program is null;
        kart.KarsiUniversite = program?.UniversiteAdi ?? g.KarsiUniversite!.Trim();
        kart.KarsiProgram = program?.ProgramAdi ?? g.KarsiProgram!.Trim();
        PuaniYaz(kart, SecilenPuan.Yok);

        kart.KarsiDersKodu = g.KarsiDersKodu!.Trim();
        kart.KarsiDersAdi = g.KarsiDersAdi!.Trim();
        kart.YerelKredi = g.YerelKredi!.Value;
        kart.KarsiAkts = g.KarsiAkts;
        kart.KarsiOgretimDiliId = g.KarsiOgretimDiliId!.Value;
        kart.YazOkuluBaslangic = g.YazOkuluBaslangic!.Value;
        kart.YazOkuluBitis = g.YazOkuluBitis!.Value;
        kart.TakvimBaglantisi = Bos(g.TakvimBaglantisi);
        kart.IcerikBaglantisi = Bos(g.IcerikBaglantisi);
        kart.IcerikBelgeId = g.IcerikBelgeId;

        static string? Bos(string? metin) => string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();
    }

    public async Task<IReadOnlyList<string>> KartSilAsync(YazOkuluBasvurusu b, int kartId, CancellationToken iptal = default)
    {
        if (b.Durum != YazOkuluBasvuruDurumu.Taslak) return [TaslakDegil];
        if (YazOkuluFormKurallari.DonemEngeli(b.Donem) is { } engel) return [engel];
        if (b.Kartlar.SingleOrDefault(k => k.Id == kartId) is not { } kart) return ["Ders kartı bulunamadı."];
        b.Kartlar.Remove(kart);
        _db.YazOkuluDersKartlari.Remove(kart);
        return await KaydetAsync(b, iptal);
    }

    /// <summary>2. adımda karşı program araması; öğrencinin yılına ve sınavına göre.</summary>
    public async Task<IReadOnlyList<OsymProgramSecenegi>> ProgramAraAsync(YazOkuluBasvurusu b, string? arama, CancellationToken iptal = default) =>
        b.PuanSinavi is { } sinav ? await puanlar.ProgramAraAsync(b.YerlestigiYil, sinav, arama, iptal) : [];

    /// <summary>
    /// Başvurunun ön kontrolleri (Md. 18). Gönderilmiş başvuruda yalnızca dondurulmuş değerler kullanılır; taslakta profil
    /// ve taban puanlar kaydedilmeden güncel hâlleriyle okunur. Dersin bölümde açılma durumu her zaman günceldir.
    /// </summary>
    public async Task<BasvuruKontrolleri?> OnKontrollerAsync(int basvuruId, CancellationToken iptal = default)
    {
        var b = await AyrintiSorgusu(_db).AsNoTrackingWithIdentityResolution().SingleOrDefaultAsync(x => x.Id == basvuruId, iptal);
        if (b is null) return null;
        if (b.Durum == YazOkuluBasvuruDurumu.Taslak) await ProfilVePuanlariYenileAsync(b, iptal);

        var dersler = b.Kartlar.Select(k => k.DersId).ToList();
        var durumlar = await _db.DersYazOkuluDurumlari.AsNoTracking().Where(d => d.Yil == b.Donem.Yil && dersler.Contains(d.DersId))
            .ToDictionaryAsync(d => d.DersId, d => d.Durum, iptal);
        return YazOkuluOnKontrolleri.Hesapla(b, durumlar, ayar);
    }

    /// <summary>3. adımda gösterilecek eksikler; gönderimde transaction içinde yeniden denetlenir.</summary>
    public async Task<IReadOnlyList<string>> EksiklerAsync(YazOkuluBasvurusu b, CancellationToken iptal = default) =>
        YazOkuluFormKurallari.GonderimEksikleri(b, await ProfilVarMiAsync(b, iptal), YazOkuluFormKurallari.DonemEngeli(b.Donem) is null, ayar);

    /// <summary>
    /// 3. adım: başvuruyu gönderir. Eksik varsa hiçbir şey değişmez. Profil bilgileri, taban puanlar ve (kaynağı varsa) GANO
    /// gönderim anındaki değerleriyle dondurulur. Ön kontrol uyuşmazlığı gönderimi engellemez.
    /// </summary>
    public async Task<IReadOnlyList<string>> GonderAsync(int basvuruId, CancellationToken iptal = default)
    {
        _db.ChangeTracker.Clear();
        try
        {
            var ogrenciNo = await _db.YazOkuluBasvurulari.Where(b => b.Id == basvuruId).Select(b => b.Ogrenci.UserName).SingleOrDefaultAsync(iptal);
            // Dış kaynağa transaction açılmadan sorulur.
            var gano = await GanoOkuAsync(bilgiKaynagi, ogrenciNo, iptal);

            await using var islem = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, iptal);
            if (await GetirAsync(basvuruId, iptal) is not { } b) return ["Başvuru bulunamadı."];
            if (b.Durum != YazOkuluBasvuruDurumu.Taslak) return ["Başvuru zaten gönderilmiş."];
            await ProfilVePuanlariYenileAsync(b, iptal);
            var eksikler = await EksiklerAsync(b, iptal);
            if (eksikler.Count > 0)
            {
                _db.ChangeTracker.Clear();
                return eksikler;
            }

            var simdi = zaman.GetUtcNow().UtcDateTime;
            b.Gano = gano?.Gano is { } deger ? decimal.Round(deger, YazOkuluFormKurallari.GanoOndalikBasamak, MidpointRounding.ToZero) : null;
            b.GanoKaynagi = gano?.KaynakAdi?.Trim();
            b.GanoCekilmeZamani = gano is null ? null : gano.CekilmeZamaniUtc ?? simdi;
            b.Durum = YazOkuluBasvuruDurumu.Gonderildi;
            b.GonderilmeZamani = simdi;
            b.GuncellenmeZamani = simdi;
            await denetim.YazAsync(IslemTuru.YazOkuluBasvurusuGonderildi, OgrenciAktoru(b),
                new { yazOkuluBasvuruId = b.Id, b.BasvuruNo, yil = b.Donem.Yil, b.MufredatId, dersSayisi = b.Kartlar.Count });
            await islem.CommitAsync(iptal);
            return [];
        }
        catch (Exception hata) when (hata is DbUpdateConcurrencyException || SqlHatasi.KilitlenmeMi(hata))
        {
            _db.ChangeTracker.Clear();
            return [Cakisma];
        }
    }

    /// <summary>Yalnızca gönderilmemiş taslak silinir; kartları ve belge kayıtları birlikte, dosyaları sonra kaldırılır.</summary>
    public async Task<IReadOnlyList<string>> TaslagiSilAsync(YazOkuluBasvurusu b, CancellationToken iptal = default)
    {
        if (b.Durum != YazOkuluBasvuruDurumu.Taslak) return [TaslakDegil];
        var dosyalar = b.Belgeler.Select(d => d.DepoAdi).ToList();
        var aktor = OgrenciAktoru(b);
        _db.YazOkuluBasvurulari.Remove(b);
        try
        {
            await denetim.YazAsync(IslemTuru.TaslakSilindi, aktor, new { modul = "YazOkulu", yazOkuluBasvuruId = b.Id, b.BasvuruNo });
        }
        catch (DbUpdateConcurrencyException)
        {
            _db.ChangeTracker.Clear();
            return [Cakisma];
        }
        belgeler.DosyalariSil(dosyalar);
        return [];
    }

    // ---- Yardımcılar ----

    /// <summary>
    /// Öğrencinin giremediği alanları kaynağından yazar: profil kopyası, numaradan yerleşme yılı ve taban puanlar. Kaynak
    /// yoksa alan boşalır; eski veya başka yıla ait değer kalmaz.
    /// </summary>
    private async Task ProfilVePuanlariYenileAsync(YazOkuluBasvurusu b, CancellationToken iptal)
    {
        var profil = await _db.OgrenciProfilleri.AsNoTracking().SingleOrDefaultAsync(p => p.KullaniciId == b.OgrenciKullaniciId, iptal);
        var no = b.Ogrenci?.UserName ?? await _db.Users.Where(u => u.Id == b.OgrenciKullaniciId).Select(u => u.UserName).SingleAsync(iptal);
        b.GirisTuru = profil?.GirisTuru;
        b.OgretimTuru = profil?.OgretimTuru;
        b.ProfilGirisYili = profil?.GirisYili;
        b.PuanSinavi = profil is null ? null : TabanPuanSecimi.Sinav(profil.GirisTuru);
        b.YerlestigiYil = YazOkuluFormKurallari.YerlestigiYil(no, zaman.GetLocalNow().Year);

        var kendi = b is { YerlestigiYil: { } yil, PuanSinavi: { } sinav } ? await puanlar.KendiPuanAsync(yil, sinav, iptal) : SecilenPuan.Yok;
        b.KendiTabanPuani = kendi.Puan;
        b.KendiPuanTabloId = kendi.TabloId;

        foreach (var kart in b.Kartlar)
        {
            PuaniYaz(kart, b is { YerlestigiYil: { } y, PuanSinavi: { } s } && kart.OsymProgramPuani is { } program
                ? await puanlar.KarsiPuanAsync(y, s, program, iptal)
                : SecilenPuan.Yok);
        }
    }

    private static void PuaniYaz(YazOkuluDersKarti kart, SecilenPuan puan)
    {
        kart.KarsiTabanPuani = puan.Puan;
        kart.KarsiPuanKaynakYili = puan.KaynakYil;
        kart.KarsiPuanKaynagi = puan.Kaynak;
    }

    /// <summary>Kaynaktan geçerli GANO; kapalı kaynak, hata, zaman aşımı veya geçersiz değerde null (Karar K-03).</summary>
    public static async Task<GanoSonucu?> GanoOkuAsync(IOgrenciBilgiKaynagi? kaynak, string? ogrenciNo, CancellationToken iptal)
    {
        if (kaynak is null || string.IsNullOrWhiteSpace(ogrenciNo)) return null;
        using var sure = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        sure.CancelAfter(GanoZamanAsimi);
        try
        {
            var sonuc = await kaynak.GanoGetirAsync(ogrenciNo, sure.Token);
            return GanoGosterimiHazirlayici.Bicimle(sonuc) is null ? null : sonuc;
        }
        catch (Exception) when (!iptal.IsCancellationRequested)
        {
            return null; // GANO'suz gönderilir; ilgili kontrol "kontrol edilemedi" verir
        }
    }

    // Kart işlemleri de başvuru satırını günceller: aynı anda iki pencereden eklenen kartlar ders sınırını aşamaz.
    private async Task<IReadOnlyList<string>> KaydetAsync(YazOkuluBasvurusu b, CancellationToken iptal)
    {
        b.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        _db.Entry(b).Property(x => x.GuncellenmeZamani).IsModified = true;
        try
        {
            await _db.SaveChangesAsync(iptal);
            return [];
        }
        catch (DbUpdateException hata) when (hata is DbUpdateConcurrencyException || SqlHatasi.BenzersizlikMi(hata))
        {
            _db.ChangeTracker.Clear();
            return [Cakisma];
        }
    }

    private Task<bool> ProfilVarMiAsync(YazOkuluBasvurusu b, CancellationToken iptal) =>
        _db.OgrenciProfilleri.AnyAsync(p => p.KullaniciId == b.OgrenciKullaniciId, iptal);

    private Task<YazOkuluBasvurusu?> DonemdekiAsync(string kullaniciId, int donemId, CancellationToken iptal) =>
        AyrintiSorgusu(_db).SingleOrDefaultAsync(b => b.OgrenciKullaniciId == kullaniciId && b.YazOkuluDonemiId == donemId, iptal);

    private static DenetimAktoru OgrenciAktoru(YazOkuluBasvurusu b) => new(b.OgrenciKullaniciId, b.Ogrenci.UserName ?? "", Roller.Ogrenci);

    /// <summary>Sayacı tek deyimle artırır (BasvuruServisi deseni); eşzamanlı iki taslak aynı numarayı alamaz.</summary>
    private async Task<int> SonrakiSiraAsync(short yil, CancellationToken iptal)
    {
        while (true)
        {
            var artan = await _db.Database
                .SqlQuery<int>($"UPDATE [YazOkuluNoSayaclari] SET [SonSira] = [SonSira] + 1 OUTPUT INSERTED.[SonSira] AS [Value] WHERE [Yil] = {yil}")
                .ToListAsync(iptal);
            if (artan.Count == 1) return artan[0];

            var sayac = new YazOkuluNoSayaci { Yil = yil, SonSira = 1 };
            _db.YazOkuluNoSayaclari.Add(sayac);
            try
            {
                await _db.SaveChangesAsync(iptal);
                return 1;
            }
            catch (DbUpdateException hata) when (SqlHatasi.BenzersizlikMi(hata))
            {
                _db.Entry(sayac).State = EntityState.Detached; // sayacı başka bir istek oluşturdu; yeniden artır
            }
        }
    }
}
