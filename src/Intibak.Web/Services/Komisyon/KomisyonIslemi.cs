using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Panel;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.Komisyon;

/// <summary>İşlemi yapan personel; işlem anındaki kullanıcı adı ve rolüyle kayda yazılır.</summary>
public sealed record IslemYapan(string KullaniciId, string KullaniciAdi, string Rol);

/// <summary>Bir komisyon işleminin uyguladığı değişikliğin sonucu: hata yoksa kaydedilecek tür ve ayrıntı.</summary>
public sealed record IslemAdimi(IReadOnlyList<string> Hatalar, IslemTuru Tur, object? Ayrinti)
{
    public static IslemAdimi Basarili(IslemTuru tur, object ayrinti) => new([], tur, ayrinti);

    public static IslemAdimi Basarili(IslemTuru tur, Func<object> ayrinti) => new([], tur, ayrinti);

    public static IslemAdimi Hatali(IReadOnlyList<string> hatalar) => new(hatalar, default, null);
}

/// <summary>İşlemin sonucu. Başarılıysa <see cref="YeniSurum"/>, başvurunun sonraki işlem için beklenecek sürümüdür.</summary>
public sealed record KomisyonIslemSonucu(IReadOnlyList<string> Hatalar, byte[]? YeniSurum)
{
    public bool Basarili => Hatalar.Count == 0;
}

/// <summary>
/// Komisyon işlemlerinin ortak çerçevesi (B6 kararları 20–24). Tek transaction içinde: başvuruyu yükler, ön koşulları
/// (<see cref="KomisyonIslemKurallari"/>) ve beklenen sürümü denetler, değişikliği uygular, ilk işlemde durumu
/// "İnceleniyor" yapar, işlem kaydını ekler ve kaydeder. Başvuru satırı her işlemde güncellendiği için rowversion değişir;
/// arada başka bir üye değişiklik yaptıysa kayıt reddedilir. Herhangi bir hata değişikliği ve işlem kaydını birlikte geri
/// alır. Kilitleme yoktur. Yetki (Komisyon politikası, <c>KayitIslemleri.Degerlendir</c>) çağıran uç noktada denetlenir.
/// </summary>
public sealed class KomisyonIslemi(IntibakDbContext db, TimeProvider zaman, BasvuruSureTakibi sureTakibi)
{
    private static readonly JsonSerializerOptions JsonAyarlari = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <param name="durumUygunMu">İşlemin yapılabileceği durumlar (ör. <see cref="IntibakKurallari.DegerlendirilebilirMi"/>).</param>
    /// <param name="uygula">Değişikliği izlenen varlıklara uygular; kaydetmez. Hata dönerse hiçbir şey yazılmaz.</param>
    public async Task<KomisyonIslemSonucu> CalistirAsync(int basvuruId, byte[] beklenenSurum, IslemYapan yapan,
        Func<BasvuruDurumu, bool> durumUygunMu, Func<MuafiyetBasvurusu, CancellationToken, Task<IslemAdimi>> uygula,
        CancellationToken iptal = default)
    {
        await using var islem = await db.Database.BeginTransactionAsync(iptal);
        try
        {
            var basvuru = await db.MuafiyetBasvurulari.Include(b => b.Donem).SingleOrDefaultAsync(b => b.Id == basvuruId, iptal);
            if (basvuru is null) return Hata([KomisyonIslemKurallari.Bulunamadi]);
            if (!BasvuruKurallari.GuncelDonemMi(basvuru.Donem, sureTakibi.Bugun))
                return Hata([KomisyonIslemKurallari.ArsivDonemi]);

            var engeller = KomisyonIslemKurallari.Engeller(basvuru.Durum, basvuru.MufredatId, durumUygunMu);
            if (engeller.Count > 0) return Hata(engeller);
            if (!basvuru.SurumDamgasi.AsSpan().SequenceEqual(beklenenSurum)) return Hata([KomisyonIslemKurallari.Cakisma]);

            // Kaydederken UPDATE ... WHERE SurumDamgasi = beklenen; arada değiştiyse 0 satır etkilenir.
            db.Entry(basvuru).Property(b => b.SurumDamgasi).OriginalValue = beklenenSurum;

            var eskiDurum = basvuru.Durum;
            var adim = await uygula(basvuru, iptal);
            if (adim.Hatalar.Count > 0) return Hata(adim.Hatalar);

            if (basvuru.Durum == eskiDurum) basvuru.Durum = KomisyonIslemKurallari.IlkIslemSonrasi(eskiDurum);
            // Değer aynı kalsa da başvuru satırı güncellenir: rowversion değişir ve eşzamanlı işlem algılanır.
            db.Entry(basvuru).Property(b => b.Durum).IsModified = true;

            var ayrinti = adim.Ayrinti;
            if (ayrinti is Func<object> kayitSonrasiAyrinti)
            {
                // Yeni eşleştirmede SQL'in ürettiği kimlik denetim kaydına yazılır.
                await db.SaveChangesAsync(iptal);
                ayrinti = kayitSonrasiAyrinti();
            }
            db.IslemKayitlari.Add(new IslemKaydi
            {
                Zaman = zaman.GetUtcNow().UtcDateTime,
                KullaniciId = yapan.KullaniciId,
                KullaniciAdi = yapan.KullaniciAdi,
                Rol = yapan.Rol,
                Tur = adim.Tur,
                BasvuruId = basvuru.Id,
                Ayrinti = JsonSerializer.Serialize(new
                {
                    islem = ayrinti,
                    durum = basvuru.Durum == eskiDurum ? null : new { eski = eskiDurum, yeni = basvuru.Durum },
                }, JsonAyarlari),
            });

            await db.SaveChangesAsync(iptal);
            await islem.CommitAsync(iptal);
            return new KomisyonIslemSonucu([], basvuru.SurumDamgasi);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Hata([KomisyonIslemKurallari.Cakisma]);
        }

        // Commit edilmeyen transaction, using sonunda geri alınır; izlenen değişiklikler de bırakılır.
        KomisyonIslemSonucu Hata(IReadOnlyList<string> hatalar)
        {
            db.ChangeTracker.Clear();
            return new KomisyonIslemSonucu(hatalar, null);
        }
    }
}
