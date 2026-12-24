using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

/// <summary>
/// Muafiyet başvurusunun taslak işlemleri. Kayda erişim yetkisi controller'da <c>IAuthorizationService</c> ile denetlenir;
/// burada yalnızca durum kuralları uygulanır (taslak dışında değişiklik yok).
/// </summary>
public class BasvuruServisi(IntibakDbContext db, TimeProvider zaman, BelgeServisi belgeler, IDenetimKaydi denetim)
{
    private const int NumaraDenemeSayisi = 5;

    /// <summary>Öğrencinin başvurusu (en fazla bir tane); sorgu öğrencinin kendi kimliğiyle sınırlıdır.</summary>
    public Task<MuafiyetBasvurusu?> OgrencininBasvurusuAsync(string kullaniciId) =>
        db.MuafiyetBasvurulari.Include(b => b.Donem).SingleOrDefaultAsync(b => b.OgrenciKullaniciId == kullaniciId);

    /// <summary>Kimliğe göre başvuru. Çağıran, kullanıcının bu kayda erişimini ayrıca denetlemelidir.</summary>
    public Task<MuafiyetBasvurusu?> GetirAsync(int id) =>
        db.MuafiyetBasvurulari.Include(b => b.Donem).SingleOrDefaultAsync(b => b.Id == id);

    /// <summary>
    /// Yeni taslak açar ve numarasını verir. Öğrencinin zaten başvurusu varsa onu döner (Md. 10: bir kez başvuru).
    /// Aynı anda iki taslak açılırsa veritabanındaki benzersiz indeks ikincisini engeller; o durumda da mevcut kayıt döner.
    /// </summary>
    public async Task<MuafiyetBasvurusu> TaslakAcAsync(string kullaniciId)
    {
        if (await OgrencininBasvurusuAsync(kullaniciId) is { } mevcut) return mevcut;

        var simdi = zaman.GetUtcNow().UtcDateTime;
        var yil = zaman.GetLocalNow().Year;

        for (var deneme = 1; ; deneme++)
        {
            var basvuru = new MuafiyetBasvurusu
            {
                BasvuruNo = BasvuruKurallari.BasvuruNo(yil, await SonrakiSiraAsync(yil)),
                OgrenciKullaniciId = kullaniciId,
                OlusturulmaZamani = simdi,
                GuncellenmeZamani = simdi,
            };
            db.MuafiyetBasvurulari.Add(basvuru);
            try
            {
                await db.SaveChangesAsync();
                return basvuru;
            }
            catch (DbUpdateException hata) when (BenzersizlikIhlali(hata, out var indeks))
            {
                db.Entry(basvuru).State = EntityState.Detached;
                if (indeks.Contains(nameof(MuafiyetBasvurusu.OgrenciKullaniciId), StringComparison.Ordinal))
                {
                    return (await OgrencininBasvurusuAsync(kullaniciId))!;
                }
                // Sayaç kullanıldığı için beklenmez (ör. elle eklenmiş kayıt); sıradaki numarayla yeniden denenir.
                if (deneme == NumaraDenemeSayisi) throw;
            }
        }
    }

    public async Task KayitBilgileriniKaydetAsync(MuafiyetBasvurusu basvuru, string geldigiUniversite, string geldigiFakulteProgram)
    {
        TaslakOlmali(basvuru);
        basvuru.GeldigiUniversite = geldigiUniversite;
        basvuru.GeldigiFakulteProgram = geldigiFakulteProgram;
        basvuru.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Yalnızca gönderilmemiş taslak silinir (kullanıcı kararı, 29.10.2026). Numarası yeniden kullanılmaz. Belge kayıtları
    /// veritabanında birlikte silinir (cascade); diskteki dosyaları kayıtlar silindikten sonra kaldırılır.
    /// </summary>
    public async Task TaslagiSilAsync(MuafiyetBasvurusu basvuru)
    {
        TaslakOlmali(basvuru);
        var dosyalar = await db.Belgeler.Where(b => b.BasvuruId == basvuru.Id).Select(b => b.DepoAdi).ToListAsync();
        db.MuafiyetBasvurulari.Remove(basvuru);
        await denetim.YazAsync(IslemTuru.TaslakSilindi, await OgrenciAktoruAsync(basvuru),
            new { basvuruId = basvuru.Id });
        belgeler.DosyalariSil(dosyalar);
    }

    /// <summary>
    /// 3. adım. "Tüm uygun dersler" seçilirse gerekçe ve ders işaretleri temizlenir. "Seçilen dersler"de yalnızca bu
    /// başvurunun başarısız olmayan dersleri işaretlenebilir; başka kimlikler yok sayılır (istekten gelen kimliğe güvenilmez).
    /// Gerekçenin zorunluluğu gönderimde denetlenir; taslak eksik hâliyle kaydedilebilir.
    /// </summary>
    public async Task TalebiKaydetAsync(MuafiyetBasvurusu basvuru, MuafiyetTalebiTuru tur, string? gerekce, IReadOnlyCollection<int> secilenDersler)
    {
        TaslakOlmali(basvuru);
        if (!Enum.IsDefined(tur)) throw new ArgumentOutOfRangeException(nameof(tur));

        var secilen = tur == MuafiyetTalebiTuru.SecilenDersler;
        basvuru.TalepTuru = tur;
        basvuru.TalepGerekcesi = secilen && !string.IsNullOrWhiteSpace(gerekce) ? gerekce.Trim() : null;
        foreach (var ders in await db.TranskriptDersleri.Where(d => d.BasvuruId == basvuru.Id).ToListAsync())
        {
            ders.MuafiyetIsteniyor = secilen && secilenDersler.Contains(ders.Id) && !DersKurallari.BasarisizMi(ders.HarfNotu);
        }
        basvuru.GuncellenmeZamani = zaman.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
    }

    /// <summary>Eksiksizlik kontrolünün girdisi; başvurunun güncel kayıtlarından üretilir.</summary>
    public async Task<GonderimGirdisi> GonderimGirdisiAsync(MuafiyetBasvurusu basvuru) => new(
        await db.OgrenciProfilleri.AnyAsync(p => p.KullaniciId == basvuru.OgrenciKullaniciId),
        !string.IsNullOrEmpty(basvuru.GeldigiUniversite) && !string.IsNullOrEmpty(basvuru.GeldigiFakulteProgram),
        basvuru.TalepTuru,
        basvuru.TalepGerekcesi,
        await db.Belgeler.Where(b => b.BasvuruId == basvuru.Id)
            .Select(b => new KontrolBelgesi(b.Id, b.Tur, b.KontrolDurumu, b.OrijinalAd)).ToListAsync(),
        await db.TranskriptDersleri.Where(d => d.BasvuruId == basvuru.Id).OrderBy(d => d.Sira)
            .Select(d => new KontrolDersi(d.Id, d.Kod, d.HarfNotu, d.YabanciDil, d.IcerikBelgeId, d.MuafiyetIsteniyor, d.Akts, d.HaftalikSaat)).ToListAsync(),
        await db.Mufredatlar.AnyAsync(m => m.Gecerli));

    /// <summary>
    /// 4. adım: başvuruyu gönderir. Eksiksizlik kontrolü burada, tek transaction içinde yeniden yapılır; eksik varsa
    /// hiçbir şey değişmez ve eksikler döner. Dönem gönderim tarihinden atanır (Md. 6), kayıt şekli ve öğretim türü
    /// profilden kopyalanır, başvuru o anki geçerli müfredata bağlanır (Md. 27). Durum yalnızca hâlâ taslaksa değişir;
    /// aynı başvuru iki kez gönderilemez.
    /// </summary>
    public async Task<IReadOnlyList<string>> GonderAsync(MuafiyetBasvurusu basvuru)
    {
        TaslakOlmali(basvuru);
        await using var islem = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        var eksikler = GonderimKontrolu.Eksikler(await GonderimGirdisiAsync(basvuru));
        if (eksikler.Count > 0) return eksikler;

        var profil = await db.OgrenciProfilleri.AsNoTracking().SingleAsync(p => p.KullaniciId == basvuru.OgrenciKullaniciId);
        // Eksiklik kontrolü geçerli müfredatın varlığını aynı transaction'da denetledi.
        var mufredatId = await db.Mufredatlar.Where(m => m.Gecerli).Select(m => m.Id).SingleAsync();
        var (akademikYil, donemTuru) = BasvuruKurallari.DonemBelirle(DateOnly.FromDateTime(zaman.GetLocalNow().DateTime));
        var donemId = await DonemKimligiAsync(akademikYil, donemTuru);
        var simdi = zaman.GetUtcNow().UtcDateTime;

        var degisen = await db.MuafiyetBasvurulari
            .Where(b => b.Id == basvuru.Id && b.Durum == BasvuruDurumu.Taslak)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Durum, BasvuruDurumu.Yeni)
                .SetProperty(b => b.DonemId, donemId)
                .SetProperty(b => b.MufredatId, mufredatId)
                .SetProperty(b => b.GonderilmeZamani, simdi)
                .SetProperty(b => b.GuncellenmeZamani, simdi)
                .SetProperty(b => b.KayitSekli, profil.GirisTuru)
                .SetProperty(b => b.OgretimTuru, profil.OgretimTuru));
        if (degisen != 1) return ["Başvuru zaten gönderilmiş."];

        await denetim.YazAsync(IslemTuru.BasvuruGonderildi, await OgrenciAktoruAsync(basvuru),
            new { donemId, mufredatId }, basvuru.Id);
        await islem.CommitAsync();
        return [];
    }

    private async Task<DenetimAktoru> OgrenciAktoruAsync(MuafiyetBasvurusu basvuru)
    {
        var ad = await db.Users.Where(u => u.Id == basvuru.OgrenciKullaniciId).Select(u => u.UserName).SingleAsync();
        return new DenetimAktoru(basvuru.OgrenciKullaniciId, ad ?? "", Roller.Ogrenci);
    }

    // Dönem kaydı yoksa oluşturulur; aynı anda oluşturulmuşsa mevcut kayıt kullanılır.
    internal async Task<int> DonemKimligiAsync(short akademikYil, DonemTuru tur)
    {
        if (await db.Donemler.Where(d => d.AkademikYil == akademikYil && d.Tur == tur).Select(d => (int?)d.Id).SingleOrDefaultAsync() is { } id)
        {
            return id;
        }
        var donem = new Donem { AkademikYil = akademikYil, Tur = tur };
        db.Donemler.Add(donem);
        await db.SaveChangesAsync();
        return donem.Id;
    }

    /// <summary>
    /// Yılın sayacını tek deyimle artırıp yeni değeri döner; silinen taslağın numarası böylece yeniden verilmez.
    /// Yılın sayacı yoksa, o yıl verilmiş en büyük numaranın sırasıyla başlatılır (sayaçtan önce açılmış taslaklar için).
    /// </summary>
    internal async Task<int> SonrakiSiraAsync(int yil)
    {
        var y = (short)yil;
        while (true)
        {
            var artan = await db.Database
                .SqlQuery<int>($"UPDATE [BasvuruNoSayaclari] SET [SonSira] = [SonSira] + 1 OUTPUT INSERTED.[SonSira] AS [Value] WHERE [Yil] = {y}")
                .ToListAsync();
            if (artan.Count == 1) return artan[0];

            // Numaralar sabit uzunlukta olduğu için metin sıralaması sayı sıralamasıyla aynıdır.
            var onek = BasvuruKurallari.BasvuruNoOneki(yil);
            var enBuyuk = await db.MuafiyetBasvurulari
                .Where(b => b.BasvuruNo.StartsWith(onek))
                .MaxAsync(b => (string?)b.BasvuruNo);
            var ilk = (BasvuruKurallari.BasvuruNoSirasi(enBuyuk) ?? 0) + 1;

            var sayac = new BasvuruNoSayaci { Yil = y, SonSira = ilk };
            db.BasvuruNoSayaclari.Add(sayac);
            try
            {
                await db.SaveChangesAsync();
                return ilk;
            }
            catch (DbUpdateException hata) when (BenzersizlikIhlali(hata, out _))
            {
                // Sayacı aynı anda başka bir istek oluşturdu; artırma yeniden denenir.
                db.Entry(sayac).State = EntityState.Detached;
            }
        }
    }

    private static void TaslakOlmali(MuafiyetBasvurusu basvuru)
    {
        if (!BasvuruKurallari.DegistirilebilirMi(basvuru.Durum))
        {
            throw new InvalidOperationException("Gönderilmiş başvuru değiştirilemez veya silinemez.");
        }
    }

    // SQL Server 2601 / 2627: benzersiz indeks veya anahtar ihlali. İleti, ihlal edilen indeksin adını içerir.
    private static bool BenzersizlikIhlali(DbUpdateException hata, out string indeks)
    {
        indeks = string.Empty;
        if (hata.InnerException is not SqlException { Number: 2601 or 2627 } sql) return false;
        indeks = sql.Message;
        return true;
    }
}
