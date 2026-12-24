using System.Reflection;
using Intibak.Web.Domain;
using Intibak.Web.Services.Belgeler;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Intibak.Tests.Basvuru;

public sealed class BelgeKontroluServisTestleri
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("false", false)]
    [InlineData("geçersiz", false)]
    [InlineData("true", true)]
    public async Task BayrakServisSinirindaUygulanir(string? ayar, bool etkin)
    {
        var yapilandirma = new ConfigurationBuilder().AddInMemoryCollection(
            ayar is null ? [] : new Dictionary<string, string?> { [BelgeKontrolAyarlari.EtkinlikAnahtari] = ayar }).Build();
        var depo = new BellekDeposu();
        var kontrol = new SayacliKontrol();
        var servis = new BelgeServisi(null!, depo, kontrol, TimeProvider.System,
            NullLogger<BelgeServisi>.Instance, null!, yapilandirma);
        byte[] pdf = "%PDF-sentetik"u8.ToArray();

        // Yükleme ve öğrenci adına başvuru aynı iç akıştan geçer; veritabanı kaydı bu yöntemin dışındadır.
        var hazirla = typeof(BelgeServisi).GetMethod("DosyayiHazirlaAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var sonuc = (Task<(Belge? Belge, string? Hata)>)hazirla.Invoke(servis,
            [BelgeTuru.Transkript, "sentetik.pdf", (long)pdf.Length, (Func<Stream>)(() => new MemoryStream(pdf)), TestContext.Current.CancellationToken, null])!;
        var (belge, hata) = await sonuc;

        Assert.Null(hata);
        Assert.NotNull(belge);
        Assert.Equal(etkin ? BelgeKontrolDurumu.Gecti : BelgeKontrolDurumu.KontrolEdilmedi, belge.KontrolDurumu);
        Assert.Equal(etkin ? 1 : 0, kontrol.CagriSayisi);
        Assert.Equal(etkin ? 1 : 0, depo.AcmaSayisi);
        Assert.Equal(pdf, depo.Icerik);
    }

    private sealed class SayacliKontrol : IBelgeKontrolu
    {
        public int CagriSayisi { get; private set; }

        public Task<(BelgeKontrolDurumu Durum, string? Not)> KontrolEtAsync(BelgeTuru tur, Stream icerik, CancellationToken iptal = default, string? sahibi = null)
        {
            CagriSayisi++;
            Assert.Equal(BelgeTuru.Transkript, tur);
            Assert.Equal((int)'%', icerik.ReadByte());
            return Task.FromResult<(BelgeKontrolDurumu, string?)>((BelgeKontrolDurumu.Gecti, null));
        }
    }

    private sealed class BellekDeposu : IBelgeDeposu
    {
        public int AcmaSayisi { get; private set; }
        public byte[]? Icerik { get; private set; }

        public async Task<(string DepoAdi, long Boyut, string Sha256)> KaydetAsync(Stream icerik, CancellationToken iptal = default)
        {
            using var bellek = new MemoryStream();
            await icerik.CopyToAsync(bellek, iptal);
            Icerik = bellek.ToArray();
            return ("sentetik.pdf", Icerik.Length, "sentetik");
        }

        public Stream Ac(string depoAdi)
        {
            AcmaSayisi++;
            return new MemoryStream(Icerik!);
        }

        public void Sil(string depoAdi) => Icerik = null;
    }
}
