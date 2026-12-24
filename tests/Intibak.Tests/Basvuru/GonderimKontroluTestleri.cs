using Intibak.Web.Domain;
using Intibak.Web.Services;

namespace Intibak.Tests.Basvuru;

// Sentetik başvuru verisi.
public class GonderimKontroluTestleri
{
    private static readonly KontrolBelgesi Transkript = new(1, BelgeTuru.Transkript, BelgeKontrolDurumu.KontrolEdilmedi, "transkript.pdf");
    private static readonly KontrolBelgesi Icerik = new(2, BelgeTuru.DersIcerigi, BelgeKontrolDurumu.KontrolEdilmedi, "icerik.pdf");
    private static readonly KontrolBelgesi Turkce = new(3, BelgeTuru.OnayliTurkceIcerik, BelgeKontrolDurumu.KontrolEdilmedi, "turkce.pdf");

    private static KontrolDersi Ders(int id, HarfNotu not = HarfNotu.BB, bool yabanci = false, int? belge = 2, bool secili = false,
        decimal? akts = 6, byte? saat = null) =>
        new(id, $"TST{id}", not, yabanci, belge, secili, akts, saat);

    private static GonderimGirdisi Tam(MuafiyetTalebiTuru tur = MuafiyetTalebiTuru.TumUygunDersler, string? gerekce = null,
        IReadOnlyList<KontrolBelgesi>? belgeler = null, IReadOnlyList<KontrolDersi>? dersler = null) =>
        new(true, true, tur, gerekce, belgeler ?? [Transkript, Icerik, Turkce], dersler ?? [Ders(1), Ders(2)], true);

    [Fact]
    public void EksiksizBasvuruGonderilebilir()
    {
        Assert.Empty(GonderimKontrolu.Eksikler(Tam()));
        Assert.Empty(GonderimKontrolu.Eksikler(Tam(MuafiyetTalebiTuru.SecilenDersler, "Diğer dersleri yeniden almak istiyorum.",
            dersler: [Ders(1, secili: true), Ders(2, belge: null)])));
    }

    [Fact]
    public void GecerliMufredatYokkenEksiksizBasvuruDaGonderilemez()
    {
        var eksikler = GonderimKontrolu.Eksikler(Tam() with { GecerliMufredatVar = false });

        var eksik = Assert.Single(eksikler);
        Assert.Contains("geçerli müfredatı henüz tanımlanmadığı", eksik);
        Assert.Contains("taslağınız korunur", eksik);
    }

    [Fact]
    public void GecerliMufredatYoklugunaDigerEksiklerEklenir()
    {
        var eksikler = GonderimKontrolu.Eksikler(new GonderimGirdisi(false, true, MuafiyetTalebiTuru.TumUygunDersler, null,
            [Transkript, Icerik], [Ders(1)], false));

        Assert.Equal(2, eksikler.Count);
        Assert.Contains("Profiliniz doldurulmamış.", eksikler);
    }

    [Fact]
    public void BosBasvurudaButunEksiklerBirlikteListelenir()
    {
        var eksikler = GonderimKontrolu.Eksikler(new GonderimGirdisi(false, false, null, null, [], [], true));

        Assert.Contains("Profiliniz doldurulmamış.", eksikler);
        Assert.Contains(eksikler, e => e.StartsWith("1. adım"));
        Assert.Contains("2. adım: transkript yüklenmemiş.", eksikler);
        Assert.Contains("2. adım: transkriptteki dersler girilmemiş.", eksikler);
        Assert.Contains("3. adım: muafiyet talebi seçilmemiş.", eksikler);
    }

    [Fact]
    public void TranskriptOlmadanGonderilemez()
    {
        Assert.Contains("2. adım: transkript yüklenmemiş.", GonderimKontrolu.Eksikler(Tam(belgeler: [Icerik])));
    }

    [Fact]
    public void KontroldenGecmeyenBelgeEngeller_KontrolEdilmemisEngellemez()
    {
        var gecmedi = Icerik with { Kontrol = BelgeKontrolDurumu.Gecmedi };
        Assert.Contains(GonderimKontrolu.Eksikler(Tam(belgeler: [Transkript, gecmedi])), e => e.Contains("“icerik.pdf” belgesi kontrolden geçmedi"));
        Assert.Empty(GonderimKontrolu.Eksikler(Tam(belgeler: [Transkript, Icerik])));
    }

    [Fact]
    public void TalepEdilenHerDersinIcerikBelgesiOlmali()
    {
        var eksikler = GonderimKontrolu.Eksikler(Tam(dersler: [Ders(1), Ders(2, belge: null), Ders(3, belge: 1)]));

        Assert.Equal(["TST2: içerik belgesi seçilmemiş.", "TST3: içerik belgesi seçilmemiş."], eksikler); // 1 = transkript, içerik değil
    }

    [Fact]
    public void SilinmisBelgeyeBaglananDersEksikSayilir()
    {
        Assert.Contains("TST1: içerik belgesi seçilmemiş.", GonderimKontrolu.Eksikler(Tam(dersler: [Ders(1, belge: 99)])));
    }

    [Fact]
    public void YabanciDildekiDersOnayliTurkceIcerikIster()
    {
        Assert.Contains("TST1: yabancı dilde alındığı için onaylı Türkçe içerik belgesi seçilmeli.",
            GonderimKontrolu.Eksikler(Tam(dersler: [Ders(1, yabanci: true, belge: 2)])));
        Assert.Empty(GonderimKontrolu.Eksikler(Tam(dersler: [Ders(1, yabanci: true, belge: 3)])));
    }

    [Fact]
    public void SecilenDerslerdeGerekceVeEnAzBirDersZorunlu()
    {
        var eksikler = GonderimKontrolu.Eksikler(Tam(MuafiyetTalebiTuru.SecilenDersler, "  "));

        Assert.Contains("3. adım: muafiyet istediğiniz dersleri işaretleyin.", eksikler);
        Assert.Contains("3. adım: seçmediğiniz derslerden neden muafiyet istemediğinizi yazın.", eksikler);
    }

    [Fact]
    public void SecilmeyenDersinIcerigiAranmaz()
    {
        Assert.Empty(GonderimKontrolu.Eksikler(Tam(MuafiyetTalebiTuru.SecilenDersler, "Gerekçe",
            dersler: [Ders(1, secili: true), Ders(2, belge: null, yabanci: true)])));
    }

    [Fact]
    public void BasarisizDerslerTalepEdilmezVeIcerikIstemez()
    {
        KontrolDersi[] dersler = [Ders(1), Ders(2, HarfNotu.FF, belge: null), Ders(3, HarfNotu.F, belge: null, secili: true), Ders(4, HarfNotu.NotsuzBasarili)];

        Assert.Equal([1, 4], GonderimKontrolu.TalepEdilenDersler(MuafiyetTalebiTuru.TumUygunDersler, dersler).Select(d => d.Id));
        Assert.Empty(GonderimKontrolu.TalepEdilenDersler(MuafiyetTalebiTuru.SecilenDersler, dersler)); // F işaretli olsa da
        Assert.Empty(GonderimKontrolu.Eksikler(Tam(dersler: dersler)));
    }

    [Fact]
    public void YalnizcaBasarisizDersVarsaTalepEdilecekDersYok()
    {
        Assert.Contains("3. adım: muafiyet istenebilecek (başarısız olmayan) ders yok.",
            GonderimKontrolu.Eksikler(Tam(dersler: [Ders(1, HarfNotu.FF)])));
    }

    [Fact]
    public void TalepTuruYokkenTalepEdilenDersYok()
    {
        Assert.Empty(GonderimKontrolu.TalepEdilenDersler(null, [Ders(1)]));
    }

    // ---- R8: AKTS'si olmayan derste haftalık saat ----

    [Fact]
    public void AktsYoksaHaftalikSaatleGonderilebilir()
    {
        Assert.Empty(GonderimKontrolu.Eksikler(Tam(dersler: [Ders(1, akts: null, saat: 3), Ders(2)])));
    }

    [Fact]
    public void AktsVeSaatYoksaGonderilemez()
    {
        var eksikler = GonderimKontrolu.Eksikler(Tam(dersler: [Ders(1, akts: null, saat: null), Ders(2)]));
        Assert.Equal(["2. adım: TST1 dersinde AKTS yazmıyorsa haftalık ders saatini girin."], eksikler);
    }

    [Fact]
    public void AktsVeSaatKuraliTalepDisiDersteDeAranir() // ders formuyla aynı kural: bütün transkript derslerinde
    {
        var eksikler = GonderimKontrolu.Eksikler(Tam(dersler: [Ders(1), Ders(2, HarfNotu.FF, belge: null, akts: null, saat: null)]));
        Assert.Contains("2. adım: TST2 dersinde AKTS yazmıyorsa haftalık ders saatini girin.", eksikler);
    }
}
