using Intibak.Web.Domain;
using Intibak.Web.Services.Panel;

namespace Intibak.Tests.Panel;

/// <summary>
/// Bellekte panel verisi; sentetik başvurular. Gerçek veri kaynağının aksine taslağı ELEMEZ: böylece taslağın
/// personele görünmemesinin sayfa modeli ve kayıt bazlı yetkiyle de sağlandığı sınanır.
/// </summary>
public sealed class BellekPanelVerisi : IBasvuruPaneliVerisi
{
    public static readonly Donem Guz2026 = new() { Id = 1, AkademikYil = 2026, Tur = DonemTuru.Guz };
    public static readonly Donem Bahar2025 = new() { Id = 2, AkademikYil = 2025, Tur = DonemTuru.Bahar };

    public const string SentetikTelefon = "05550000000";

    public List<MuafiyetBasvurusu> Basvurular { get; } = [];
    public List<OgrenciProfili> Profiller { get; } = [];

    public BellekPanelVerisi()
    {
        var ogrenci = new Kullanici { Id = "ogr-gonderen", UserName = "100000201", AdSoyad = "Sentetik Öğrenci" };
        var taslakSahibi = new Kullanici { Id = "ogr-taslak", UserName = "100000202", AdSoyad = "Taslak Sahibi" };

        var gonderilmis = new MuafiyetBasvurusu
        {
            Id = 1, BasvuruNo = "M-2026-90001", OgrenciKullaniciId = ogrenci.Id, Ogrenci = ogrenci, Durum = BasvuruDurumu.Yeni,
            DonemId = Guz2026.Id, Donem = Guz2026, GeldigiUniversite = "Sentetik Üniversite", GeldigiFakulteProgram = "Sentetik Program",
            KayitSekli = GirisTuru.Yks, OgretimTuru = OgretimTuru.Normal, TalepTuru = MuafiyetTalebiTuru.TumUygunDersler,
            GonderilmeZamani = new DateTime(2026, 10, 29, 12, 0, 0, DateTimeKind.Utc),
        };
        gonderilmis.Belgeler.Add(new Belge
        {
            Id = 11, BasvuruId = 1, Basvuru = gonderilmis, Tur = BelgeTuru.Transkript, OrijinalAd = "sentetik-transkript.pdf",
            DepoAdi = "yok", Sha256 = "yok",
        });
        gonderilmis.TranskriptDersleri.Add(new TranskriptDersi { Id = 21, Kod = "SNT101", Ad = "Sentetik Ders", Kredi = 3, Akts = 5, HarfNotu = HarfNotu.BB, Sira = 1 });

        var taslak = new MuafiyetBasvurusu
        {
            Id = 2, BasvuruNo = "M-2026-90002", OgrenciKullaniciId = taslakSahibi.Id, Ogrenci = taslakSahibi, Durum = BasvuruDurumu.Taslak,
            DonemId = Guz2026.Id, Donem = Guz2026,
        };
        taslak.Belgeler.Add(new Belge
        {
            Id = 12, BasvuruId = 2, Basvuru = taslak, Tur = BelgeTuru.Transkript, OrijinalAd = "taslak-belgesi.pdf",
            DepoAdi = "yok", Sha256 = "yok",
        });

        Basvurular.AddRange([gonderilmis, taslak]);
        Profiller.Add(new OgrenciProfili { KullaniciId = ogrenci.Id, CepTelefonu = SentetikTelefon, GirisTuru = GirisTuru.Yks, GirisYili = 2025 });
    }

    public Task<IReadOnlyList<DonemSayimi>> DonemSayimlariAsync() => Task.FromResult<IReadOnlyList<DonemSayimi>>(
        Basvurular.Where(b => b.Donem is not null)
            .GroupBy(b => (b.Donem!, b.Durum))
            .Select(g => new DonemSayimi(g.Key.Item1.Id, g.Key.Item1.AkademikYil, g.Key.Item1.Tur, g.Key.Durum, g.Count()))
            .ToList());

    public Task<Donem?> DonemAsync(int donemId) =>
        Task.FromResult(new[] { Guz2026, Bahar2025 }.SingleOrDefault(d => d.Id == donemId));

    public Task<IReadOnlyList<DonemSureKaydi>> DonemSureKayitlariAsync() => Task.FromResult<IReadOnlyList<DonemSureKaydi>>(
        Basvurular.Where(b => b.DonemId is not null)
            .Select(b => new DonemSureKaydi(b.DonemId!.Value, b.Durum, b.GelenYazi?.Tarih, b.GonderilmeZamani))
            .ToList());

    public Task<IReadOnlyList<ListeKaydi>> ListeAsync(int donemId) => Task.FromResult<IReadOnlyList<ListeKaydi>>(
        Basvurular.Where(b => b.DonemId == donemId)
            .Select(b => new ListeKaydi(b.Id, b.BasvuruNo, b.Ogrenci.UserName!, b.Ogrenci.AdSoyad, b.GeldigiUniversite,
                b.GonderilmeZamani, b.Durum, b.GelenYazi?.Sayi, b.GelenYazi?.Tarih))
            .ToList());

    public Task<MuafiyetBasvurusu?> BasvuruAsync(int basvuruId) => Task.FromResult(Basvurular.SingleOrDefault(b => b.Id == basvuruId));

    public Task<OgrenciProfili?> ProfilAsync(string kullaniciId) => Task.FromResult(Profiller.SingleOrDefault(p => p.KullaniciId == kullaniciId));

    public Task<Belge?> BelgeAsync(int basvuruId, int belgeId) =>
        Task.FromResult(Basvurular.SelectMany(b => b.Belgeler).SingleOrDefault(x => x.Id == belgeId && x.BasvuruId == basvuruId));
}
