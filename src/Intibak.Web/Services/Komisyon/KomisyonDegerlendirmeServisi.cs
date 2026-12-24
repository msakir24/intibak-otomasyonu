using Intibak.Web.Data;
using Intibak.Web.Domain;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services.Komisyon;

/// <summary>Komisyon değerlendirmesinin veri tabanına yazılan ilk işlemleri.</summary>
public sealed class KomisyonDegerlendirmeServisi(IntibakDbContext db, KomisyonIslemi islemler, TimeProvider zaman)
{
    public Task<KomisyonIslemSonucu> EslestirmeKaydetAsync(int basvuruId, byte[] beklenenSurum, IslemYapan yapan,
        EslestirmeTalebi talep, CancellationToken iptal = default) =>
        islemler.CalistirAsync(basvuruId, beklenenSurum, yapan,
            durum => durum is BasvuruDurumu.Yeni or BasvuruDurumu.Inceleniyor,
            async (basvuru, ct) =>
            {
                var tamBasvuru = await db.MuafiyetBasvurulari
                    .Include(b => b.TranskriptDersleri)
                    .Include(b => b.Eslestirmeler).ThenInclude(e => e.Kaynaklar)
                    .Include(b => b.Eslestirmeler).ThenInclude(e => e.Hedefler)
                    .SingleAsync(b => b.Id == basvuru.Id, ct);
                var mufredatId = tamBasvuru.MufredatId!.Value;
                var mufredatDersleri = await db.Dersler.AsNoTracking()
                    .Where(d => d.MufredatId == mufredatId)
                    .ToDictionaryAsync(d => d.Id, d => d.Kod, ct);
                var mevcut = talep.EslestirmeId is { } id
                    ? tamBasvuru.Eslestirmeler.SingleOrDefault(e => e.Id == id)
                    : null;
                var baglam = DegerlendirmeVerisi.Baglam(tamBasvuru, mufredatDersleri, mevcut?.Id);
                var hatalar = EslestirmeDogrulamasi.Hatalar(talep, baglam);
                if (talep.EslestirmeId is not null && mevcut is null)
                    hatalar = [.. hatalar, "Eşleştirme bu başvuruya ait değil."];
                if (hatalar.Count > 0) return IslemAdimi.Hatali(hatalar);

                var yeniKayit = mevcut is null;
                var eslestirme = mevcut ?? new Eslestirme
                {
                    BasvuruId = tamBasvuru.Id,
                    Sira = (tamBasvuru.Eslestirmeler.Select(e => e.Sira).DefaultIfEmpty().Max()) + 1,
                };
                eslestirme.Karar = talep.Karar;

                if (mevcut is null)
                {
                    tamBasvuru.Eslestirmeler.Add(eslestirme);
                    db.Eslestirmeler.Add(eslestirme);
                }
                else
                {
                    db.EslestirmeKaynaklari.RemoveRange(eslestirme.Kaynaklar);
                    db.EslestirmeHedefleri.RemoveRange(eslestirme.Hedefler);
                    eslestirme.Kaynaklar.Clear();
                    eslestirme.Hedefler.Clear();
                }

                foreach (var kaynakId in talep.KaynakIdleri.Distinct())
                    eslestirme.Kaynaklar.Add(new EslestirmeKaynagi
                    {
                        BasvuruId = tamBasvuru.Id,
                        TranskriptDersiId = kaynakId,
                    });
                foreach (var hedefId in talep.HedefIdleri.Distinct())
                    eslestirme.Hedefler.Add(new EslestirmeHedefi
                    {
                        BasvuruId = tamBasvuru.Id,
                        MufredatId = mufredatId,
                        DersId = hedefId,
                    });

                return IslemAdimi.Basarili(yeniKayit ? IslemTuru.EslestirmeEklendi : IslemTuru.EslestirmeDegistirildi,
                    () => new { eslestirmeId = eslestirme.Id, kaynakIdleri = talep.KaynakIdleri, hedefIdleri = talep.HedefIdleri,
                        karar = talep.Karar });
            }, iptal);

    public Task<KomisyonIslemSonucu> EslestirmeSilAsync(int basvuruId, int eslestirmeId, byte[] beklenenSurum,
        IslemYapan yapan, CancellationToken iptal = default) =>
        islemler.CalistirAsync(basvuruId, beklenenSurum, yapan,
            durum => durum is BasvuruDurumu.Yeni or BasvuruDurumu.Inceleniyor,
            async (basvuru, ct) =>
            {
                var eslestirme = await db.Eslestirmeler
                    .Include(e => e.Kaynaklar).Include(e => e.Hedefler)
                    .SingleOrDefaultAsync(e => e.Id == eslestirmeId && e.BasvuruId == basvuru.Id, ct);
                if (eslestirme is null) return IslemAdimi.Hatali(["Eşleştirme bu başvuruya ait değil."]);

                db.Eslestirmeler.Remove(eslestirme);
                return IslemAdimi.Basarili(IslemTuru.EslestirmeKaldirildi,
                    new { eslestirmeId, kaynakIdleri = eslestirme.Kaynaklar.Select(k => k.TranskriptDersiId), hedefIdleri = eslestirme.Hedefler.Select(h => h.DersId) });
            }, iptal);

    public Task<KomisyonIslemSonucu> KararGirAsync(int basvuruId, int eslestirmeId, MuafiyetKarari karar,
        byte[] beklenenSurum, IslemYapan yapan, CancellationToken iptal = default) =>
        islemler.CalistirAsync(basvuruId, beklenenSurum, yapan,
            durum => durum is BasvuruDurumu.Yeni or BasvuruDurumu.Inceleniyor,
            async (basvuru, ct) =>
            {
                var eslestirme = await db.Eslestirmeler
                    .Include(e => e.Kaynaklar).ThenInclude(k => k.TranskriptDersi)
                    .Include(e => e.Hedefler).ThenInclude(h => h.Ders)
                    .SingleOrDefaultAsync(e => e.Id == eslestirmeId && e.BasvuruId == basvuru.Id, ct);
                if (eslestirme is null) return IslemAdimi.Hatali(["Eşleştirme bu başvuruya ait değil."]);
                if (!Enum.IsDefined(karar)) return IslemAdimi.Hatali(["Kararı listeden seçin."]);

                var satir = DegerlendirmeVerisi.Satir(eslestirme);
                var bicim = IntibakKurallari.Bicim(satir);
                if (!IntibakKurallari.KararIzinliMi(bicim, karar))
                    return IslemAdimi.Hatali(["Bu eşleştirme biçiminde seçilen karar kullanılamaz."]);
                if (karar != MuafiyetKarari.MuafDegil && !IntibakKurallari.CcKosuluSaglaniyorMu(satir))
                    return IslemAdimi.Hatali(["Kaynak derslerden biri CC altında; yalnızca “Muaf değil” kararı verilebilir (SÜ-Y Md. 8/1)."]);

                eslestirme.Karar = karar;
                return IslemAdimi.Basarili(IslemTuru.KararGirildi,
                    new { eslestirmeId, karar = IntibakKurallari.KararAdi(karar) });
            }, iptal);

    public Task<KomisyonIslemSonucu> KomisyonNotuKaydetAsync(int basvuruId, string? not, byte[] beklenenSurum,
        IslemYapan yapan, CancellationToken iptal = default) =>
        islemler.CalistirAsync(basvuruId, beklenenSurum, yapan,
            durum => durum is BasvuruDurumu.Yeni or BasvuruDurumu.Inceleniyor,
            (basvuru, _) =>
            {
                var temiz = string.IsNullOrWhiteSpace(not) ? null : not.Trim();
                if (temiz?.Length > KomisyonIslemKurallari.KomisyonNotuEnUzun)
                    return Task.FromResult(IslemAdimi.Hatali([$"Komisyon notu en fazla {KomisyonIslemKurallari.KomisyonNotuEnUzun} karakter olabilir."]));
                basvuru.KomisyonNotu = temiz;
                return Task.FromResult(IslemAdimi.Basarili(IslemTuru.KomisyonNotuGirildi,
                    new { notGirildi = temiz is not null, karakterSayisi = temiz?.Length ?? 0 }));
            }, iptal);

    public Task<KomisyonIslemSonucu> KarariTamamlaAsync(int basvuruId, byte? elleSinif, byte? yariyil,
        byte[] beklenenSurum, IslemYapan yapan, CancellationToken iptal = default) =>
        islemler.CalistirAsync(basvuruId, beklenenSurum, yapan, IntibakKurallari.TamamlanabilirMi,
            async (basvuru, ct) =>
            {
                if (basvuru.MufredatId is not { } mufredatId)
                    return IslemAdimi.Hatali([KomisyonIslemKurallari.MufredatYok]);
                var mufredat = await db.Mufredatlar.AsNoTracking().SingleAsync(m => m.Id == mufredatId, ct);
                if (mufredat.ProgramAkts is not > 0m)
                    return IslemAdimi.Hatali(["Müfredatın program AKTS değeri tanımlı değil."]);

                var tamBasvuru = await DegerlendirmeIcinGetirAsync(basvuru.Id, ct);
                var kaynaklar = DegerlendirmeVerisi.TalepEdilenDersler(tamBasvuru.TalepTuru, tamBasvuru.TranskriptDersleri)
                    .Select(DegerlendirmeVerisi.Kaynak).ToList();
                var eslestirmeSatirlari = DegerlendirmeVerisi.Satirlar(tamBasvuru.Eslestirmeler);
                var tamamlama = IntibakKurallari.Tamamla(new TamamlamaGirdisi(
                    basvuru.Durum, kaynaklar, eslestirmeSatirlari, mufredat.ProgramAkts.Value,
                    tamBasvuru.KayitSekli, elleSinif, yariyil));
                if (!tamamlama.Tamamlanabilir || tamamlama.Sonuc is not { } sonuc)
                    return IslemAdimi.Hatali(tamamlama.Engeller);

                basvuru.MuafAkts = sonuc.MuafAkts;
                basvuru.IntibakSinifi = sonuc.Sinif;
                basvuru.SinifElleGirildi = sonuc.SinifElleGirildi;
                basvuru.IntibakYariyili = sonuc.Yariyil;
                basvuru.MuafiyetSiniri = sonuc.MuafiyetSiniri;
                basvuru.KararTamamlanmaZamani = zaman.GetUtcNow().UtcDateTime;
                basvuru.KararTamamlayanKullaniciId = yapan.KullaniciId;
                var ayar = await BelgeAyarlariServisi.KaydiOkuAsync(db, ct);
                basvuru.KararImzalari = JsonSerializer.Serialize(BelgeAyarlariServisi.IcerigiOku(ayar).Uyeler);
                basvuru.Durum = BasvuruDurumu.KararHazir;
                return IslemAdimi.Basarili(IslemTuru.KararTamamlandi, new
                {
                    sonuc.MuafAkts,
                    sonuc.Sinif,
                    sonuc.SinifElleGirildi,
                    sonuc.Yariyil,
                    sonuc.MuafiyetSiniri,
                });
            }, iptal);

    public Task<KomisyonIslemSonucu> KarariYenidenAcAsync(int basvuruId, byte[] beklenenSurum,
        IslemYapan yapan, CancellationToken iptal = default) =>
        islemler.CalistirAsync(basvuruId, beklenenSurum, yapan, IntibakKurallari.YenidenAcilabilirMi,
            (basvuru, _) =>
            {
                basvuru.Durum = BasvuruDurumu.Inceleniyor;
                basvuru.MuafAkts = null;
                basvuru.IntibakSinifi = null;
                basvuru.SinifElleGirildi = null;
                basvuru.IntibakYariyili = null;
                basvuru.MuafiyetSiniri = null;
                basvuru.KararTamamlanmaZamani = null;
                basvuru.KararTamamlayanKullaniciId = null;
                basvuru.KararImzalari = null;
                return Task.FromResult(IslemAdimi.Basarili(IslemTuru.KararYenidenAcildi, new { oncekiDurum = BasvuruDurumu.KararHazir }));
            }, iptal);

    private Task<MuafiyetBasvurusu> DegerlendirmeIcinGetirAsync(int basvuruId, CancellationToken iptal) =>
        db.MuafiyetBasvurulari
            .Include(b => b.TranskriptDersleri)
            .Include(b => b.Eslestirmeler).ThenInclude(e => e.Kaynaklar).ThenInclude(k => k.TranskriptDersi)
            .Include(b => b.Eslestirmeler).ThenInclude(e => e.Hedefler).ThenInclude(h => h.Ders)
            .SingleAsync(b => b.Id == basvuruId, iptal);
}
