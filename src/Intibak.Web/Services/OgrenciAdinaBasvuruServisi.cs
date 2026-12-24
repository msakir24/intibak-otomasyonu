using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Services;

public sealed record OgrenciAdinaBasvuruSonucu(int? DonemId, IReadOnlyList<int> BasvuruIdleri, IReadOnlyList<string> Hatalar);

public sealed class OgrenciAdinaBasvuruServisi(
    IntibakDbContext db, BasvuruServisi basvurular, BelgeServisi belgeler, TimeProvider zaman, IDenetimKaydi denetim)
{
    public const int EnFazlaOgrenci = 10;
    public const long ToplamDosyaSiniri = 120L * 1024 * 1024;
    public const long IstekSiniri = ToplamDosyaSiniri + 2 * 1024 * 1024;

    public DateOnly Bugun => DateOnly.FromDateTime(zaman.GetLocalNow().DateTime);

    private sealed record YuklenecekBelge(int No, BelgeTuru Tur, IFormFile Dosya);
    private sealed record HazirOgrenci(string No, OgrenciAdinaBasvuruSatiri Satir, List<YuklenecekBelge> Dosyalar,
        List<TranskriptDersi> Dersler);

    public async Task<OgrenciAdinaBasvuruSonucu> OlusturAsync(OgrenciAdinaBasvuruFormu form, DenetimAktoru aktor, CancellationToken ct)
    {
        var sayi = form.Sayi?.Trim();
        var bugun = Bugun;
        if (form.Tarih is not { } tarih || tarih == default || tarih > bugun ||
            string.IsNullOrEmpty(sayi) || sayi.Length > 80 || sayi.Any(char.IsControl))
            return Hata("Gelen yazının geçerli tarihini ve sayısını girin.");

        var (akademikYil, donemTuru) = BasvuruKurallari.DonemBelirle(tarih);
        if ((akademikYil, donemTuru) != BasvuruKurallari.DonemBelirle(bugun))
            return Hata("Gelen yazının tarihi güncel döneme ait olmalıdır. Arşiv dönemlerine başvuru eklenemez.");

        if (form.Ogrenciler.Count is < 1 or > EnFazlaOgrenci)
            return Hata($"Bir seferde 1–{EnFazlaOgrenci} öğrenci girin.");

        var hatalar = new List<string>();
        var hazir = form.Ogrenciler.Select((satir, i) => SatiriHazirla(satir, i + 1, hatalar)).ToList();
        var nolar = hazir.Select(o => o.No).ToArray();
        if (nolar.Distinct(StringComparer.Ordinal).Count() != nolar.Length)
            hatalar.Add("Aynı öğrenci numarası birden fazla kez girilmiş.");
        if (hazir.SelectMany(o => o.Dosyalar).Sum(b => b.Dosya.Length) > ToplamDosyaSiniri)
            hatalar.Add("Bir seferde yüklenen dosyaların toplamı en fazla 120 MB olabilir.");
        if (hatalar.Count > 0) return new(null, [], hatalar);

        var profiller = await ProfilleriGetirAsync(nolar, ct);
        if (OgrenciHatasi(nolar, profiller) is { } ogrenciHatasi) return Hata(ogrenciHatasi);
        if (!await db.Mufredatlar.AnyAsync(m => m.Gecerli, ct))
            return Hata("Bölümün geçerli müfredatı tanımlanmadan başvuru oluşturulamaz.");

        var dosyaAdlari = new List<string>();
        // Taahhüdün sunucuya ulaşıp ulaşmadığı belirsizse dosyalar silinmez.
        var taahhutBasladi = false;
        try
        {
            var belgelerByOgrenci = new List<Dictionary<int, Belge>>();
            foreach (var ogrenci in hazir)
            {
                var kayitlar = new Dictionary<int, Belge>();
                foreach (var b in ogrenci.Dosyalar)
                {
                    var (belge, hata) = await belgeler.DosyayiHazirlaAsync(b.Tur, b.Dosya.FileName, b.Dosya.Length,
                        b.Dosya.OpenReadStream, ct);
                    var belgeAdi = BelgeKurallari.Ad(b.Tur);
                    if (belge is null) return Hata($"{ogrenci.No} · {belgeAdi}: {hata}");
                    dosyaAdlari.Add(belge.DepoAdi);

                    if (belge.KontrolDurumu == BelgeKontrolDurumu.Gecmedi)
                        return Hata($"{ogrenci.No} · {belgeAdi}: Belge kontrolden geçmedi.");
                    if (belge.KontrolDurumu == BelgeKontrolDurumu.KontrolEdilmedi)
                    {
                        belge.KontrolDurumu = BelgeKontrolDurumu.ElleDogrulandi;
                        belge.KontrolNotu = "Komisyon, öğrenci adına kayıt sırasında belgeyi elle doğruladı.";
                    }
                    kayitlar.Add(b.No, belge);
                }
                belgelerByOgrenci.Add(kayitlar);
            }

            var simdi = zaman.GetUtcNow().UtcDateTime;
            await using var islem = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            // Sayaç güncellemesi tüm başvuru yazarlarının kullandığı ilk yazma işlemidir.
            var numaralar = new List<string>();
            foreach (var _ in hazir)
                numaralar.Add(BasvuruKurallari.BasvuruNo(bugun.Year, await basvurular.SonrakiSiraAsync(bugun.Year)));

            profiller = await ProfilleriGetirAsync(nolar, ct);
            if (OgrenciHatasi(nolar, profiller) is { } guncelHata) return Hata(guncelHata);
            var mufredatId = await db.Mufredatlar.Where(m => m.Gecerli).Select(m => (int?)m.Id).SingleOrDefaultAsync(ct);
            if (mufredatId is null) return Hata("Bölümün geçerli müfredatı tanımlanmadan başvuru oluşturulamaz.");

            var donemId = await basvurular.DonemKimligiAsync(akademikYil, donemTuru);
            var yazi = await db.GelenYazilar.SingleOrDefaultAsync(y => y.DonemId == donemId && y.Sayi == sayi && y.Tarih == tarih, ct)
                ?? new GelenYazi { DonemId = donemId, Sayi = sayi, Tarih = tarih, Guncellendi = simdi };
            if (yazi.Id != 0 && await db.MuafiyetBasvurulari.AnyAsync(b => b.GelenYaziId == yazi.Id && b.UstYaziId != null, ct))
                return Hata("Bu gelen yazı için üst yazı hazırlanmış. Bu yazıya yeni başvuru eklenemez.");
            yazi.Guncellendi = simdi;

            var kaydedilenler = new List<MuafiyetBasvurusu>();
            for (var i = 0; i < hazir.Count; i++)
            {
                var o = hazir[i];
                var profil = profiller[o.No].Profil!;
                var kayitlar = belgelerByOgrenci[i];
                foreach (var ders in o.Dersler)
                {
                    ders.IcerikBelge = ders.IcerikBelgeId is { } no ? kayitlar[no] : null;
                    ders.IcerikBelgeId = null;
                }
                var basvuru = new MuafiyetBasvurusu
                {
                    BasvuruNo = numaralar[i],
                    OgrenciKullaniciId = profil.KullaniciId,
                    GelenYazi = yazi,
                    DonemId = donemId,
                    MufredatId = mufredatId,
                    Durum = BasvuruDurumu.Yeni,
                    GeldigiUniversite = o.Satir.GeldigiUniversite!.Trim(),
                    GeldigiFakulteProgram = o.Satir.GeldigiFakulteProgram!.Trim(),
                    KayitSekli = profil.GirisTuru,
                    OgretimTuru = profil.OgretimTuru,
                    TalepTuru = o.Satir.TalepTuru,
                    TalepGerekcesi = o.Satir.TalepTuru == MuafiyetTalebiTuru.SecilenDersler ? o.Satir.TalepGerekcesi!.Trim() : null,
                    Belgeler = kayitlar.Values.ToList(),
                    TranskriptDersleri = o.Dersler,
                    OlusturulmaZamani = simdi,
                    GuncellenmeZamani = simdi,
                    GonderilmeZamani = simdi,
                };
                db.MuafiyetBasvurulari.Add(basvuru);
                kaydedilenler.Add(basvuru);
            }

            await db.SaveChangesAsync(ct);
            foreach (var b in kaydedilenler)
            {
                var elleDogrulananBelgeler = b.Belgeler.Where(belge => belge.KontrolDurumu == BelgeKontrolDurumu.ElleDogrulandi)
                    .Select(belge => belge.Id).ToArray();
                await denetim.YazAsync(IslemTuru.BasvuruGonderildi, aktor,
                    new { ogrenciAdina = true, donemId, mufredatId, gelenYaziId = yazi.Id, elleDogrulananBelgeler }, b.Id);
            }
            ct.ThrowIfCancellationRequested();
            taahhutBasladi = true;
            await islem.CommitAsync(CancellationToken.None);
            return new(donemId, kaydedilenler.Select(b => b.Id).ToArray(), []);
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 or 1205 })
        {
            return Hata("Kayıtlar eşzamanlı değişti. Öğrencilerin başvuru durumunu kontrol edip yeniden deneyin.");
        }
        catch (SqlException e) when (e.Number == 1205)
        {
            return Hata("Kayıtlar eşzamanlı değişti. Öğrencilerin başvuru durumunu kontrol edip yeniden deneyin.");
        }
        finally
        {
            if (!taahhutBasladi) belgeler.DosyalariSil(dosyaAdlari);
        }
    }

    private static HazirOgrenci SatiriHazirla(OgrenciAdinaBasvuruSatiri satir, int sira, List<string> hatalar)
    {
        var no = satir.OgrenciNo?.Trim() ?? "";
        var ilk = hatalar.Count;
        void Ekle(string hata) => hatalar.Add($"{sira}. öğrenci: {hata}");
        if (no.Length is < 5 or > 12 || !no.All(char.IsAsciiDigit)) Ekle("Öğrenci numarası 5–12 rakam olmalıdır.");
        if (!GecerliMetin(satir.GeldigiUniversite, BasvuruKurallari.UniversiteEnUzun) ||
            !GecerliMetin(satir.GeldigiFakulteProgram, BasvuruKurallari.FakulteProgramEnUzun))
            Ekle("Öğrencinin geldiği üniversiteyi ve fakülte/programı girin.");
        if (satir.TalepTuru is not (MuafiyetTalebiTuru.TumUygunDersler or MuafiyetTalebiTuru.SecilenDersler))
            Ekle("Dilekçedeki muafiyet kapsamını seçin.");
        if (satir.TalepTuru == MuafiyetTalebiTuru.SecilenDersler &&
            (satir.TalepGerekcesi?.Trim() is not { Length: > 0 } gerekce || gerekce.Length > BasvuruKurallari.GerekceEnUzun))
            Ekle("Seçilmeyen derslerin gerekçesini girin.");
        if (!satir.BelgelerDogrulandi) Ekle("Belgelerin ve talep edilen ders içeriklerinin elle doğrulandığını onaylayın.");

        var dosyalar = new List<YuklenecekBelge>();
        if (satir.Dilekce is { } dilekce) dosyalar.Add(new(100, BelgeTuru.Dilekce, dilekce));
        else Ekle("Dilekçe PDF'sini yükleyin.");
        if (satir.Transkript is { } transkript) dosyalar.Add(new(101, BelgeTuru.Transkript, transkript));
        else Ekle("Transkript PDF'sini yükleyin.");
        if (satir.Icerikler.Count + satir.OnayliIcerikler.Count == 0) Ekle("Ders içeriklerini yükleyin.");
        dosyalar.AddRange(satir.Icerikler.Select((b, i) => new YuklenecekBelge(i + 1, BelgeTuru.DersIcerigi, b)));
        dosyalar.AddRange(satir.OnayliIcerikler.Select((b, i) => new YuklenecekBelge(-i - 1, BelgeTuru.OnayliTurkceIcerik, b)));
        if (dosyalar.Count > BelgeKurallari.EnFazlaBelgeSayisi) Ekle($"En fazla {BelgeKurallari.EnFazlaBelgeSayisi} belge yükleyin.");

        var dersler = new List<TranskriptDersi>();
        if (satir.Dersler.Count is < 1 or > DersKurallari.EnFazlaDersSayisi)
            Ekle($"Transkriptten 1–{DersKurallari.EnFazlaDersSayisi} ders girin.");
        foreach (var (ders, i) in satir.Dersler.Select((ders, i) => (ders, i + 1)))
        {
            var (kredi, _) = DersKurallari.KrediAktsCoz(ders.Kredi);
            var (akts, aktsHata) = DersKurallari.KrediAktsCoz(ders.Akts);
            var (saat, saatHata) = DersKurallari.HaftalikSaatCoz(ders.HaftalikSaat);
            if (!GecerliMetin(ders.Kod, DersKurallari.KodEnUzun) || !GecerliMetin(ders.Ad, DersKurallari.AdEnUzun) ||
                kredi is null || aktsHata is not null || saatHata is not null ||
                !DersKurallari.AktsVeyaSaatVar(akts, saat) || ders.HarfNotu is not { } harfNotu || !Enum.IsDefined(harfNotu))
            {
                Ekle($"{i}. dersin kodunu, adını, kredisini, AKTS veya saat bilgisini ve notunu kontrol edin.");
                continue;
            }
            if (ders.IcerikBelgeId is { } belgeNo && !dosyalar.Any(b => b.No == belgeNo &&
                b.Tur is BelgeTuru.DersIcerigi or BelgeTuru.OnayliTurkceIcerik))
            {
                Ekle($"{ders.Kod}: Bu öğrenci için yüklenen içerik belgelerinden birini seçin.");
                continue;
            }
            dersler.Add(new TranskriptDersi
            {
                Kod = ders.Kod!.Trim(), Ad = ders.Ad!.Trim(), Sira = i, Kredi = kredi.Value, Akts = akts,
                HaftalikSaat = saat, HarfNotu = harfNotu, YabanciDil = ders.YabanciDil, IcerikBelgeId = ders.IcerikBelgeId,
                MuafiyetIsteniyor = satir.TalepTuru == MuafiyetTalebiTuru.SecilenDersler &&
                    ders.MuafiyetIsteniyor && !DersKurallari.BasarisizMi(harfNotu),
            });
        }
        if (ilk == hatalar.Count)
        {
            var girdi = new GonderimGirdisi(true, true, satir.TalepTuru, satir.TalepGerekcesi,
                dosyalar.Select(b => new KontrolBelgesi(b.No, b.Tur, BelgeKontrolDurumu.KontrolEdilmedi, b.Dosya.FileName)).ToList(),
                dersler.Select(d => new KontrolDersi(d.Sira, d.Kod, d.HarfNotu, d.YabanciDil, d.IcerikBelgeId,
                    d.MuafiyetIsteniyor, d.Akts, d.HaftalikSaat)).ToList(), true);
            foreach (var hata in GonderimKontrolu.Eksikler(girdi)) Ekle(hata);
        }
        return new(no, satir, dosyalar, dersler);
    }

    private sealed record OgrenciDurumu(OgrenciProfili? Profil, bool BasvuruVar);

    private Task<Dictionary<string, OgrenciDurumu>> ProfilleriGetirAsync(string[] nolar, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => nolar.Contains(u.UserName!) &&
                db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roller.Ogrenci)))
            .Select(u => new
            {
                No = u.UserName!,
                Profil = db.OgrenciProfilleri.FirstOrDefault(p => p.KullaniciId == u.Id),
                BasvuruVar = db.MuafiyetBasvurulari.Any(b => b.OgrenciKullaniciId == u.Id),
            })
            .ToDictionaryAsync(u => u.No, u => new OgrenciDurumu(u.Profil, u.BasvuruVar), ct);

    private static string? OgrenciHatasi(string[] nolar, Dictionary<string, OgrenciDurumu> profiller)
    {
        foreach (var no in nolar)
        {
            if (!profiller.TryGetValue(no, out var ogrenci)) return $"{no} numaralı öğrenci hesabı bulunamadı.";
            if (ogrenci.BasvuruVar) return $"{no} numaralı öğrencinin mevcut başvurusu veya taslağı var.";
            if (ogrenci.Profil is null) return $"{no} numaralı öğrencinin profili doldurulmamış.";
        }
        return null;
    }

    private static bool GecerliMetin(string? metin, int sinir) =>
        metin?.Trim() is { Length: > 0 } temiz && temiz.Length <= sinir && !temiz.Any(char.IsControl);

    private static OgrenciAdinaBasvuruSonucu Hata(string hata) => new(null, [], [hata]);
}
