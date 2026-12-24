using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.MufredatAktarimi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Intibak.Tests.Mufredat;

/// <summary>
/// Gerçek müfredat dosyalarından üretilen kaydedilecek varlık ağacı (B4). Veritabanı kullanılmaz: ağaç bellekte incelenir;
/// veritabanının benzersiz indeks ve CHECK kısıtları modelden okunarak karşılaştırılır.
/// </summary>
public class MufredatEslestiriciTestleri
{
    private static readonly DateTime Simdi = new(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc);

    private static readonly MufredatReferanslari Referanslar = new(
        [new("Türkçe", 1), new("İngilizce", 2)],
        [new("Teknik", 1), new("Sosyal", 2)]);

    private static readonly Lazy<AktarilacakMufredat> Dogrulanmis = new(() =>
    {
        var bildirimler = new AktarimBildirimleri();
        var dosya = CsvOkuyucu.KlasorOku(Path.Combine(AppContext.BaseDirectory, "MufredatVerisi", "BilgisayarMuhendisligi-NO-2026"));
        var yapi = YapiDogrulayici.Dogrula(dosya, bildirimler)!;
        var sonuc = SatirDogrulayici.Dogrula(yapi, Referanslar, bildirimler);
        Assert.Empty(bildirimler.Tumu);
        return sonuc!;
    });

    private static Intibak.Web.Domain.Mufredat Agac() => MufredatEslestirici.Varliklar(Dogrulanmis.Value, Simdi);

    [Fact]
    public void YeniVeGecersizMufredatOlusur()
    {
        var m = Agac();
        Assert.Equal(0, m.Id); // yeni kayıt: kimliği veritabanı verir, mevcut kayıt güncellenmez
        Assert.False(m.Gecerli);
        Assert.Equal(Dogrulanmis.Value.Ad, m.Ad);
        Assert.Equal(Simdi, m.OlusturulmaZamani);
    }

    [Fact]
    public void KayitSayilariDosyaylaAyni()
    {
        var m = Agac();
        Assert.Equal(118, m.Dersler.Count);
        Assert.Equal(5, m.SecmeliHavuzlar.Count);
        Assert.Equal(5, m.SecmeliHavuzlar.Sum(h => h.SecimKurallari.Count));
        Assert.Equal(73, m.SecmeliHavuzlar.Sum(h => h.HavuzDersleri.Count));
        Assert.Equal(13, m.Dersler.Sum(d => d.KaynakFarklari.Count));
        Assert.All(m.Dersler, d => Assert.Equal(0, d.Id));
    }

    [Fact]
    public void YerelKrediVeAktsAyriAktarilir()
    {
        var dosya = Dogrulanmis.Value.Dersler.ToDictionary(d => d.Kod);
        Assert.All(Agac().Dersler, d =>
        {
            Assert.Equal(dosya[d.Kod].Kredi, d.Kredi);
            Assert.Equal(dosya[d.Kod].Akts, d.Akts);
        });
        var fizik = Assert.Single(Agac().Dersler, d => d.Kod == "3301152");
        Assert.Equal((3.5m, 6m, (byte?)3, (byte?)1), (fizik.Kredi, fizik.Akts, fizik.TeorikSaat, fizik.UygulamaSaat));
    }

    [Fact]
    public void IcerikUydurulmaz_IcerikDurumuTutarlidir()
    {
        Assert.All(Agac().Dersler, d =>
        {
            Assert.Equal(IcerikDurumu.Alinmadi, d.IcerikDurumu);
            Assert.Null(MufredatKurallari.IcerikTutarsizligi(d.IcerikDurumu, d.Icerik, d.IcerikKaynagi, d.IcerikAlinmaZamani));
        });
        Assert.All(Agac().Dersler, d => Assert.Empty(d.YazOkuluDurumlari)); // yaz okulu durumu kaynaklarda yok
    }

    [Fact]
    public void DosyadakiIcerikKaynagiylaBirlikteAktarilir()
    {
        var ders = Dogrulanmis.Value.Dersler[0] with { Icerik = "1. hafta: sentetik içerik" };
        var m = MufredatEslestirici.Varliklar(Dogrulanmis.Value with { Dersler = [ders] , HavuzDersleri = [], KaynakFarklari = [] }, Simdi);

        var d = Assert.Single(m.Dersler);
        Assert.Equal(IcerikDurumu.Mevcut, d.IcerikDurumu);
        Assert.StartsWith(MufredatEslestirici.DosyaIcerikKaynagi, d.IcerikKaynagi);
        Assert.Equal(Simdi, d.IcerikAlinmaZamani);
        Assert.Null(MufredatKurallari.IcerikTutarsizligi(d.IcerikDurumu, d.Icerik, d.IcerikKaynagi, d.IcerikAlinmaZamani));
    }

    [Fact]
    public void HavuzVeKuralIliskileriDogruNesnelereBaglanir()
    {
        var m = Agac();
        Assert.All(m.Dersler, d => Assert.Same(m, d.Mufredat));
        Assert.All(m.SecmeliHavuzlar, h =>
        {
            Assert.Same(m, h.Mufredat);
            Assert.All(h.SecimKurallari, k => Assert.Same(h, k.SecmeliHavuz));
            Assert.All(h.HavuzDersleri, b =>
            {
                Assert.Same(h, b.SecmeliHavuz);
                Assert.Contains(b, b.Ders.HavuzDersleri);
                Assert.Equal(DersTuru.Secmeli, b.Ders.Tur);
                Assert.Equal(h.SecimKurallari.Single().Yariyil, b.Ders.Yariyil);
            });
        });

        var tek5 = Assert.Single(m.SecmeliHavuzlar, h => h.Kod == "TEK-5");
        var kural = Assert.Single(tek5.SecimKurallari);
        Assert.Equal((byte)5, kural.Yariyil);
        Assert.Equal((byte)3, kural.SecimSayisi); // PDF'teki üç "5. yarıyıl teknik seçmeli ders" yuvası
        Assert.Equal(3m, kural.YuvaKredisi);
        Assert.Equal(4m, kural.YuvaAkts);
        Assert.Equal(18, tek5.HavuzDersleri.Count);
    }

    [Fact]
    public void KaynakFarklariIlgiliDerseBaglanir()
    {
        var m = Agac();
        var cevre = Assert.Single(m.Dersler, d => d.Kod == "3301776");
        var fark = Assert.Single(cevre.KaynakFarklari);
        Assert.Same(cevre, fark.Ders);
        Assert.Equal((KaynakFarkiAlani.Akts, "4", "6"), (fark.Alan, fark.EsasDeger, fark.KarsiDeger));
        Assert.Equal(4m, cevre.Akts); // derste PDF'in değeri
        Assert.All(m.Dersler.SelectMany(d => d.KaynakFarklari), f => Assert.Equal(Simdi, f.TespitZamani));
    }

    [Fact]
    public void MukerrerAktarimiVeritabaniDaEngeller()
    {
        using var db = new IntibakDbContext(new DbContextOptionsBuilder<IntibakDbContext>()
            .UseSqlServer("Server=veritabani-yok.invalid;Database=Yok").Options);
        var mufredat = db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Intibak.Web.Domain.Mufredat))!;

        var indeks = Assert.Single(mufredat.GetIndexes(), i => i.GetDatabaseName() == "UX_Mufredatlar_Ad");
        Assert.True(indeks.IsUnique);
        Assert.Null(indeks.GetFilter());
        Assert.Equal([nameof(Intibak.Web.Domain.Mufredat.Ad)], indeks.Properties.Select(p => p.Name));
    }
}
