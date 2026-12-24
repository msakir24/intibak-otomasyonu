using System.Data.Common;
using System.Reflection;
using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.YazOkulu;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Intibak.Tests.YazOkulu;

/// <summary>
/// Deadlock'un çakışma olarak bildirilmesi, sonuç e-postasının dönem başına tek gönderimi ve dönem kapalıyken taslağın
/// değiştirilememesi. SQL Server'a bağlanılmaz: bağlantı açılışı araya girici ile kesilir.
/// </summary>
public class YazOkuluEszamanlilikVeDonemTestleri
{
    private static readonly CancellationToken Iptal = TestContext.Current.CancellationToken;
    private static readonly DenetimAktoru Aktor = new("sentetik-uye", "97000001", "KomisyonBaskani");

    // ---- Deadlock tanıma ----

    [Fact]
    public void KilitlenmeIstisnaZincirininHerDuzeyindeTaninir()
    {
        var kilitlenme = SqlIstisnasi(1205);

        Assert.True(SqlHatasi.KilitlenmeMi(kilitlenme));
        Assert.True(SqlHatasi.KilitlenmeMi(new DbUpdateException("kayıt", kilitlenme)));
        Assert.True(SqlHatasi.KilitlenmeMi(new InvalidOperationException("geçici hata", new DbUpdateException("kayıt", kilitlenme))));
    }

    [Fact]
    public void BaskaHatalarKilitlenmeSayilmaz()
    {
        Assert.False(SqlHatasi.KilitlenmeMi(SqlIstisnasi(2601)));
        Assert.False(SqlHatasi.KilitlenmeMi(new DbUpdateException("kayıt", SqlIstisnasi(547))));
        Assert.False(SqlHatasi.KilitlenmeMi(new InvalidOperationException("1205")));
    }

    [Fact]
    public async Task KilitlenenSerializableIslemlerCakismaDondurur()
    {
        using var db = Baglam(new InvalidOperationException("geçici hata", new DbUpdateException("kayıt", SqlIstisnasi(1205))));

        var gorus = await Gorus(db).TamamlaAsync(1, new byte[8], Aktor, Iptal);
        Assert.Equal([YazOkuluGorusKurallari.Cakisma], gorus.Hatalar);
        Assert.Equal([YazOkuluBasvuruServisi.Cakisma], await Basvuru(db).GonderAsync(1, Iptal));
        var yayin = await Donem(db).YayinlaAsync(1, Aktor, Iptal);
        Assert.Equal([YazOkuluDonemServisi.Cakisma], yayin.Hatalar);
        Assert.Null(yayin.Eposta);
    }

    [Fact]
    public async Task BaskaVeritabaniHatasiYutulmaz()
    {
        using var db = Baglam(SqlIstisnasi(4060));

        await Assert.ThrowsAnyAsync<Exception>(() => Gorus(db).TamamlaAsync(1, new byte[8], Aktor, Iptal));
        await Assert.ThrowsAnyAsync<Exception>(() => Basvuru(db).GonderAsync(1, Iptal));
        await Assert.ThrowsAnyAsync<Exception>(() => Donem(db).YayinlaAsync(1, Aktor, Iptal));
    }

    // ---- Sonuç e-postası ----

    [Fact]
    public async Task AyniDonemdeGonderimSurerkenIkinciCagriHicbirSeyYapmaz()
    {
        // Bağlam kurulamayan bir sunucuyu gösterir: kilit tutulurken veritabanına hiç gidilmez.
        using var db = Baglam(SqlIstisnasi(4060));
        const int donemId = 987_001;

        using (var kilit = YazOkuluDonemServisi.GonderimKilidiAl(donemId))
        {
            Assert.NotNull(kilit);
            Assert.Null(YazOkuluDonemServisi.GonderimKilidiAl(donemId));
            using var baskaDonem = YazOkuluDonemServisi.GonderimKilidiAl(donemId + 1);
            Assert.NotNull(baskaDonem);

            Assert.Equal(new EpostaGonderimSonucu(0, 0, Suruyor: true), await Donem(db).EpostalariGonderAsync(donemId, Iptal));
        }

        // Kilit bırakıldı; hata ile biten gönderim de kilidi bırakır.
        await Assert.ThrowsAnyAsync<Exception>(() => Donem(db).EpostalariGonderAsync(donemId, Iptal));
        using var yeniden = YazOkuluDonemServisi.GonderimKilidiAl(donemId);
        Assert.NotNull(yeniden);
    }

    [Fact]
    public void GonderimHatasiYalnizcaGonderilmemisKaydaYazilir()
    {
        using var db = Baglam(SqlIstisnasi(4060));

        var hata = YazOkuluDonemServisi.SonucYazmaSorgusu(db, 7, hataYaziliyor: true).ToQueryString();
        var basari = YazOkuluDonemServisi.SonucYazmaSorgusu(db, 7, hataYaziliyor: false).ToQueryString();

        Assert.Contains("[SonucEpostasiZamani] IS NULL", hata);
        Assert.DoesNotContain("IS NULL", basari);
    }

    // ---- Dönem koşulu ----

    [Fact]
    public void DonemKosulu_AcikVeYayinlanmamisOlmali()
    {
        var donem = new YazOkuluDonemi { Yil = 2027, Acik = true };
        Assert.Null(YazOkuluFormKurallari.DonemEngeli(donem));

        donem.Acik = false;
        Assert.Equal(YazOkuluFormKurallari.DonemKapali, YazOkuluFormKurallari.DonemEngeli(donem));

        donem.SonucYayinlanmaZamani = new DateTime(2027, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(YazOkuluFormKurallari.SonucYayinlandi, YazOkuluFormKurallari.DonemEngeli(donem));
        donem.Acik = true;
        Assert.Equal(YazOkuluFormKurallari.SonucYayinlandi, YazOkuluFormKurallari.DonemEngeli(donem));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task DonemKapaliVeyaYayinlanmisTaslakServisteDeDegistirilemez(bool acik, bool yayinlandi)
    {
        using var db = Baglam(SqlIstisnasi(4060));
        var b = YazOkuluTestVerisi.Taslak(YazOkuluTestVerisi.Kart());
        b.Donem.Acik = acik;
        if (yayinlandi) b.Donem.SonucYayinlanmaZamani = new DateTime(2027, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        var neden = YazOkuluFormKurallari.DonemEngeli(b.Donem)!;
        var belge = b.Belgeler.Single();
        belge.Basvuru = b;
        var servis = Basvuru(db);
        var belgeler = new YazOkuluBelgeServisi(db, Modul(), null!, null!, null!, TimeProvider.System);

        Assert.Equal([neden], await servis.GenelBilgileriKaydetAsync(b, YazOkuluTestVerisi.Genel(), Iptal));
        Assert.Equal([neden], await servis.KartKaydetAsync(b, null, YazOkuluTestVerisi.Girdi(), Iptal));
        Assert.Equal([neden], await servis.KartSilAsync(b, 1, Iptal));
        Assert.Equal(neden, await belgeler.YukleAsync(b, BelgeTuru.Transkript, "a.pdf", 1, () => Stream.Null, Iptal));
        Assert.Equal(neden, await belgeler.SilAsync(belge, Iptal));
        Assert.Single(b.Kartlar);
        Assert.Single(b.Belgeler);
    }

    // ---- Yardımcılar ----

    private static YazOkuluModulu Modul() => new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [YazOkuluModulu.EtkinlikAnahtari] = "true" }).Build());

    /// <summary>Bağlantı her açılmak istendiğinde verilen hatayı atar.</summary>
    private static IntibakDbContext Baglam(Exception hata) => new(new DbContextOptionsBuilder<IntibakDbContext>()
        .UseSqlServer("Server=sunucu-yok;Database=yok;Integrated Security=true;TrustServerCertificate=true")
        .AddInterceptors(new HataAtanBaglanti(hata)).Options);

    private static YazOkuluGorusServisi Gorus(IntibakDbContext db) => new(db, Modul(), YazOkuluTestVerisi.Ayar, null!, TimeProvider.System);

    private static YazOkuluBasvuruServisi Basvuru(IntibakDbContext db) =>
        new(db, Modul(), YazOkuluTestVerisi.Ayar, null!, null!, null!, TimeProvider.System);

    private static YazOkuluDonemServisi Donem(IntibakDbContext db) =>
        new(db, Modul(), null!, null!, TimeProvider.System, NullLogger<YazOkuluDonemServisi>.Instance);

    private sealed class HataAtanBaglanti(Exception hata) : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
            throw hata;

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) => throw hata;
    }

    // SqlException'ın açık kurucusu yoktur; sunucudan gelmiş gibi, istenen hata numarasıyla yansımayla kurulur.
    private static SqlException SqlIstisnasi(int numara)
    {
        const BindingFlags Gizli = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        var kurucu = typeof(SqlError).GetConstructors(Gizli).OrderBy(k => k.GetParameters().Length).First();
        var hata = (SqlError)kurucu.Invoke(kurucu.GetParameters().Select(p =>
            p.Name == "infoNumber" ? numara
            : p.ParameterType == typeof(string) ? ""
            : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType)
            : null).ToArray());
        var liste = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;
        typeof(SqlErrorCollection).GetMethod("Add", Gizli)!.Invoke(liste, [hata]);
        var olustur = typeof(SqlException).GetMethod("CreateException", Gizli, [typeof(SqlErrorCollection), typeof(string)])!;
        return (SqlException)olustur.Invoke(null, [liste, "16.0"])!;
    }
}
