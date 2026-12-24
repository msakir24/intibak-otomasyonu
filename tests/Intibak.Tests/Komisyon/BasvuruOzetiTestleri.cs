using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;

namespace Intibak.Tests.Komisyon;

// AŞ9.6: özet ve not taslağı yalnızca kayıtlı alanlardan üretilir. Veriler sentetiktir.
public class BasvuruOzetiTestleri
{
    private static TranskriptDersi Td(int id, HarfNotu not = HarfNotu.BB, decimal? akts = 5, byte? saat = null,
        bool yabanciDil = false, int? belge = 1) =>
        new() { Id = id, Kod = $"K{id}", Ad = $"Ders {id}", HarfNotu = not, Akts = akts, HaftalikSaat = saat, Sira = id,
            YabanciDil = yabanciDil, IcerikBelgeId = belge };

    private static Ders Bd(int id, decimal akts, DersTuru tur = DersTuru.Zorunlu) =>
        new() { Id = id, Kod = $"B{id}", Ad = $"Bölüm {id}", Akts = akts, Tur = tur, TeorikSaat = 3, UygulamaSaat = 0 };

    private static MuafiyetBasvurusu Basvuru(TranskriptDersi[] dersler,
        params (int[] Kaynak, Ders[] Hedef, MuafiyetKarari? Karar)[] eslestirmeler) => new()
    {
        BasvuruNo = "M-2026-90001", OgrenciKullaniciId = "sentetik", TalepTuru = MuafiyetTalebiTuru.TumUygunDersler,
        TranskriptDersleri = dersler,
        Eslestirmeler = eslestirmeler.Select((e, i) => new Eslestirme
        {
            Id = i + 1, Sira = i + 1, Karar = e.Karar,
            Kaynaklar = e.Kaynak.Select(k => dersler.Single(d => d.Id == k))
                .Select(d => new EslestirmeKaynagi { TranskriptDersiId = d.Id, TranskriptDersi = d }).ToList(),
            Hedefler = e.Hedef.Select(h => new EslestirmeHedefi { DersId = h.Id, Ders = h }).ToList(),
        }).ToList(),
    };

    [Fact]
    public void SayilarKayitlardanCikar_BasarisizDersTalepSayilmaz()
    {
        var ozet = BasvuruOzeti.Olustur(Basvuru([Td(1), Td(2), Td(3), Td(4), Td(5, HarfNotu.FF)],
            ([1], [Bd(1, 5)], MuafiyetKarari.BB), ([2], [], MuafiyetKarari.MuafDegil), ([3], [Bd(2, 5)], null)));

        Assert.Equal((4, 3, 1), (ozet.TalepEdilen, ozet.Eslestirilen, ozet.Bekleyen));
        Assert.Equal((1, 1, 1), (ozet.Muaf, ozet.MuafDegil, ozet.Kararsiz));
        Assert.Empty(ozet.KontrolEdilecekler);
    }

    [Fact]
    public void KontrolEdileceklerKayitliDurumlardanCikar()
    {
        var ozet = BasvuruOzeti.Olustur(Basvuru(
            [Td(1, HarfNotu.DC), Td(2, akts: null), Td(3, belge: null), Td(4, yabanciDil: true), Td(5, akts: 3), Td(6)],
            ([5], [Bd(1, 6)], MuafiyetKarari.BB), ([6], [Bd(2, 5)], MuafiyetKarari.MuafDegil)));

        Assert.Equal(
        [
            "K1: not DC, CC altında; yalnızca “Muaf değil” kararı verilebilir (SÜ-Y Md. 8/1).",
            "K2: transkriptte AKTS ve haftalık saat yok.",
            "K3: içerik belgesi seçilmemiş.",
            "K4: yabancı dilde alınmış; onaylı Türkçe içeriği kontrol edin.",
            "Eşleştirme 1: kural uyarısı varken muaf kararı verilmiş; dayanağını nota yazın.",
            "Eşleştirme 2: “Muaf değil” kararının nedeni kayıtlardan çıkmıyor; nota yazın.",
        ], ozet.KontrolEdilecekler);
    }

    [Fact]
    public void NotTaslagiKararlariVeDayanaklariniYazar_KararsizEslestirmeYazilmaz()
    {
        var not = BasvuruOzeti.NotTaslagi(Basvuru(
            [Td(1), Td(2), Td(3), Td(4, HarfNotu.DC), Td(5), Td(6, akts: 2), Td(7, akts: null, saat: 4), Td(8), Td(9, HarfNotu.AA, 3), Td(10)],
            ([1], [Bd(1, 4)], MuafiyetKarari.BB),
            ([2], [Bd(2, 6)], MuafiyetKarari.BB),
            ([3], [], MuafiyetKarari.MuafDegil),
            ([4], [Bd(3, 5)], MuafiyetKarari.MuafDegil),
            ([5], [Bd(4, 5)], null),
            ([6], [Bd(5, 4, DersTuru.OrtakZorunlu)], MuafiyetKarari.BB),
            ([7], [Bd(6, 4)], MuafiyetKarari.BB),
            ([8, 9], [Bd(7, 8)], MuafiyetKarari.AA),
            ([10], [Bd(8, 5)], MuafiyetKarari.MuafDegil)));

        Assert.Equal("""
            K1 → B1: BB; alınan 5 AKTS, bölüm dersi 4 AKTS.
            K2 → B2: BB; alınan 5 AKTS, bölüm dersi 6 AKTS; 1 AKTS eksik izinli sınırda (SÜ-Y Md. 8/3).
            K3: Muaf değil; müfredatta karşılığı bulunmadı.
            K4 → B3: Muaf değil; K4: not DC, CC altında.
            K6 → B5: BB; ortak zorunlu ders, AKTS aranmadı (SÜ-Y Md. 7/1).
            K7 → B6: BB; AKTS yok, haftalık saat 4, bölüm dersi 3 (SÜ-Y Md. 8/3).
            K8 + K9 → B7: AA; alınan 8 AKTS, bölüm dersi 8 AKTS.
            K10 → B8: Muaf değil.
            """.ReplaceLineEndings("\n"), not);
    }

    [Fact]
    public void KararYoksaTaslakYok() =>
        Assert.Null(BasvuruOzeti.NotTaslagi(Basvuru([Td(1)], ([1], [Bd(1, 4)], null)), "mevcut not"));

    [Fact]
    public void MevcutNotKorunur()
    {
        var not = BasvuruOzeti.NotTaslagi(Basvuru([Td(1)], ([1], [], MuafiyetKarari.MuafDegil)), " İlk satır\r\nikinci ");

        Assert.Equal("İlk satır\nikinci\n\nK1: Muaf değil; müfredatta karşılığı bulunmadı.", not);
    }

    [Fact]
    public void TaslakNotSiniriniAsmaz_SigmayanSayisiYazilir()
    {
        var dersler = Enumerable.Range(1, 60).Select(i => Td(i)).ToArray();
        var basvuru = Basvuru(dersler, dersler.Select(d => (new[] { d.Id }, new[] { Bd(d.Id, 6) }, (MuafiyetKarari?)MuafiyetKarari.BB)).ToArray());

        var not = BasvuruOzeti.NotTaslagi(basvuru)!;

        // Tarayıcının göndereceği biçimde (\r\n) de sınırın içinde kalır.
        Assert.InRange(not.ReplaceLineEndings("\r\n").Length, 1800, KomisyonIslemKurallari.KomisyonNotuEnUzun);
        var satirlar = not.Split('\n');
        Assert.Equal($"Nota sığmayan eşleştirme: {60 - (satirlar.Length - 1)}.", satirlar[^1]);

        // Yer kalmadıysa mevcut not olduğu gibi döner.
        var dolu = new string('x', KomisyonIslemKurallari.KomisyonNotuEnUzun);
        Assert.Equal(dolu, BasvuruOzeti.NotTaslagi(basvuru, dolu));
    }
}
