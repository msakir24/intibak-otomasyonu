using Intibak.Web.Data;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.Hesap;
using Intibak.Web.Services.Obis;
using Intibak.Web.Services.YazOkulu;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Intibak.Tests.YazOkulu;

/// <summary>Yaz okulu tablolarının EF modeli, sorguların SQL'e çevrilebilmesi ve modül anahtarı. Veritabanına bağlanılmaz.</summary>
public sealed class YazOkuluModeliTestleri : IDisposable
{
    private readonly IntibakDbContext _db = new(new DbContextOptionsBuilder<IntibakDbContext>()
        .UseSqlServer("Server=veritabani-yok.invalid;Database=Yok").Options);

    public void Dispose() => _db.Dispose();

    private IEntityType Varlik<T>() => _db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(T))!;

    private string Kisit<T>(string ad) => Assert.Single(Varlik<T>().GetCheckConstraints(), k => k.Name == ad).Sql;

    private IIndex Indeks<T>(params string[] ozellikler) =>
        Assert.Single(Varlik<T>().GetIndexes(), i => i.Properties.Select(p => p.Name).SequenceEqual(ozellikler));

    [Fact]
    public void SayisalDegerlerSabittir()
    {
        Assert.Equal([1, 2, 3], Enum.GetValues<YazOkuluBasvuruDurumu>().Select(d => (int)d));
        Assert.Equal([1, 2, 3], Enum.GetValues<YazOkuluDersDurumu>().Select(d => (int)d));
        Assert.Equal([1, 2], Enum.GetValues<YazOkuluGorusu>().Select(d => (int)d));
        Assert.Equal([1, 2, 3], Enum.GetValues<TabanPuanKaynagi>().Select(d => (int)d));
        Assert.Equal([1, 2], Enum.GetValues<StajDurumu>().Select(d => (int)d));
        Assert.Equal((1, 2), ((int)OsymSinavi.Yks, (int)OsymSinavi.Dgs));
        Assert.Equal((26, 35), ((int)IslemTuru.YazOkuluDonemiAcildi, (int)IslemTuru.DersYazOkuluDurumuDegistirildi));
    }

    [Fact]
    public void BenzersizlikVeTekAcikDonemKurallariVeritabanindadir()
    {
        Assert.True(Indeks<YazOkuluDonemi>(nameof(YazOkuluDonemi.Yil)).IsUnique);
        Assert.Equal((true, "[Acik] = 1"), (Indeks<YazOkuluDonemi>(nameof(YazOkuluDonemi.Acik)).IsUnique, Indeks<YazOkuluDonemi>(nameof(YazOkuluDonemi.Acik)).GetFilter()));
        Assert.True(Indeks<YazOkuluBasvurusu>(nameof(YazOkuluBasvurusu.OgrenciKullaniciId), nameof(YazOkuluBasvurusu.YazOkuluDonemiId)).IsUnique);
        Assert.True(Indeks<YazOkuluBasvurusu>(nameof(YazOkuluBasvurusu.BasvuruNo)).IsUnique);
        Assert.True(Indeks<YazOkuluDersKarti>(nameof(YazOkuluDersKarti.BasvuruId), nameof(YazOkuluDersKarti.DersId)).IsUnique);
        Assert.True(Indeks<OsymProgramPuani>(nameof(OsymProgramPuani.TabloId), nameof(OsymProgramPuani.ProgramKodu)).IsUnique);
        var etkin = Indeks<OsymTabanPuanTablosu>(nameof(OsymTabanPuanTablosu.Yil), nameof(OsymTabanPuanTablosu.Sinav));
        Assert.Equal((true, "[Etkin] = 1"), (etkin.IsUnique, etkin.GetFilter()));
        Assert.True(Varlik<YazOkuluBasvurusu>().FindProperty(nameof(YazOkuluBasvurusu.SurumDamgasi))!.IsConcurrencyToken);
        Assert.True(Varlik<YazOkuluDonemi>().FindProperty(nameof(YazOkuluDonemi.SurumDamgasi))!.IsConcurrencyToken);
    }

    [Fact]
    public void BosOlabilenSutunluKisitlarUnknownSonucuKabulEtmez()
    {
        // SQL Server, sonucu UNKNOWN olan CHECK'i geçirir; bu yüzden IS NOT NULL açıkça yazılmalıdır.
        Assert.Contains("[Gerekce] IS NOT NULL", Kisit<YazOkuluDersKarti>("CK_YazOkuluDersKartlari_Gerekce"));
        Assert.Contains("[Gorus] IS NOT NULL", Kisit<YazOkuluDersKarti>("CK_YazOkuluDersKartlari_Gorus"));
        Assert.Contains("[KarsiTabanPuani] IS NOT NULL", Kisit<YazOkuluDersKarti>("CK_YazOkuluDersKartlari_KarsiPuan"));
        Assert.Contains("[KendiTabanPuani] IS NOT NULL", Kisit<YazOkuluBasvurusu>("CK_YazOkuluBasvurulari_KendiPuan"));
        Assert.Contains("[Gano] IS NOT NULL", Kisit<YazOkuluBasvurusu>("CK_YazOkuluBasvurulari_Gano"));
        Assert.Contains("[StajDurumu] IS NOT NULL", Kisit<YazOkuluBasvurusu>("CK_YazOkuluBasvurulari_StajTarihleri"));
        Assert.Contains("[BursDurumu] IS NOT NULL", Kisit<OsymProgramPuani>("CK_OsymProgramPuanlari_BursDurumu"));
    }

    [Fact]
    public void SilmeYalnizcaBasvurununKendiKayitlarinaYayilir()
    {
        // ÖSYM tabloları silinmez, etkinliği kaldırılır; bu yüzden onlarda yayılan silme yoktur.
        Type[] tablolar = [typeof(YazOkuluDonemi), typeof(YazOkuluBasvurusu), typeof(YazOkuluDersKarti), typeof(YazOkuluBelgesi), typeof(OsymTabanPuanTablosu), typeof(OsymProgramPuani)];
        var model = _db.GetService<IDesignTimeModel>().Model;
        var yayilan = tablolar.SelectMany(t => model.FindEntityType(t)!.GetForeignKeys()).Where(f => f.DeleteBehavior == DeleteBehavior.Cascade)
            .Select(f => (f.DeclaringEntityType.ClrType, f.PrincipalEntityType.ClrType)).ToHashSet();
        Assert.Equal(new HashSet<(Type, Type)>
        {
            (typeof(YazOkuluDersKarti), typeof(YazOkuluBasvurusu)),
            (typeof(YazOkuluBelgesi), typeof(YazOkuluBasvurusu)),
        }, yayilan);
    }

    [Fact]
    public void ModelVeSonMigrationAynidir() => Assert.False(_db.Database.HasPendingModelChanges());

    [Fact]
    public void SorgularSqleCevrilir()
    {
        string[] sorgular =
        [
            YazOkuluBasvuruServisi.AyrintiSorgusu(_db).ToQueryString(),
            EfYazOkuluVerisi.DersSorgusu(_db, 1).ToQueryString(),
            EfYazOkuluVerisi.ProgramSorgusu(_db, 1).ToQueryString(),
            YazOkuluGorusServisi.ListeSorgusu(_db, 1).ToQueryString(),
            YazOkuluDonemServisi.ListeSorgusu(_db).ToQueryString(),
            YazOkuluDonemServisi.BekleyenEpostaSorgusu(_db, 1).ToQueryString(),
            YazOkuluSonucListesiServisi.KayitSorgusu(_db, 1).ToQueryString(),
            DersYazOkuluDurumuServisi.ListeSorgusu(_db, 1, 2027).ToQueryString(),
            OsymTabanPuanServisi.ListeSorgusu(_db).ToQueryString(),
            OsymTabanPuanServisi.AramaSorgusu(_db, OsymSinavi.Yks, [2023, 2026], ["bilgisayar", "müh%"]).Take(5).ToQueryString(),
            OsymTabanPuanServisi.AdaySorgusu(_db, OsymSinavi.Yks, "S1", "Sentetik", "Program").ToQueryString(),
            OsymTabanPuanServisi.AdaySorgusu(_db, OsymSinavi.Yks, "S1", null, null).ToQueryString(),
        ];
        Assert.All(sorgular, s => Assert.Contains("SELECT", s));
        Assert.All(sorgular[9..], s => Assert.Contains("[Etkin]", s)); // değiştirilmiş tablo puan seçimine girmez
    }

    // ---- Modül anahtarı ----

    private static ServiceProvider Servisler(string? etkin)
    {
        var yapilandirma = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["YazOkulu:Etkin"] = etkin, ["YazOkulu:BolumProgramKodu:Yks"] = " SENTETIK-1 ",
        }).Build();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddSingleton<IConfiguration>(yapilandirma);
        s.AddSingleton(TimeProvider.System);
        s.AddDbContext<IntibakDbContext>(o => o.UseSqlServer("Server=veritabani-yok.invalid;Database=Yok"));
        s.AddScoped<IDenetimKaydi, DenetimKaydi>();
        s.Configure<BelgeDeposuSecenekleri>(_ => { });
        s.AddSingleton<IBelgeDeposu, BosDepo>();
        s.AddSingleton<IBelgeKontrolu, KapaliBelgeKontrolu>();
        s.AddScoped<BelgeServisi>();
        s.Configure<HesapPostaAyarlari>(_ => { });
        s.AddYazOkulu();
        return s.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static readonly Type[] ServisTurleri =
    [
        typeof(OsymTabanPuanServisi), typeof(YazOkuluBasvuruServisi), typeof(YazOkuluBelgeServisi), typeof(YazOkuluGorusServisi),
        typeof(YazOkuluDonemServisi), typeof(YazOkuluSonucListesiServisi), typeof(DersYazOkuluDurumuServisi), typeof(IYazOkuluVerisi),
    ];

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    [InlineData("evet")]
    [InlineData("")]
    public void ModulKapaliykenServisKurulamazVeUcNokta404Doner(string? deger)
    {
        using var servisler = Servisler(deger);
        using var kapsam = servisler.CreateScope();
        Assert.All(ServisTurleri, t => Assert.Throws<InvalidOperationException>(() => kapsam.ServiceProvider.GetRequiredService(t)));
        Assert.IsType<NotFoundResult>(Suz(kapsam.ServiceProvider));
    }

    [Fact]
    public void ModulAcikkenServislerKurulurVeUcNoktaCalisir()
    {
        using var servisler = Servisler("true");
        using var kapsam = servisler.CreateScope();
        Assert.All(ServisTurleri, t => Assert.NotNull(kapsam.ServiceProvider.GetRequiredService(t)));
        Assert.Null(Suz(kapsam.ServiceProvider));
        var modul = servisler.GetRequiredService<YazOkuluModulu>();
        Assert.Equal("SENTETIK-1", modul.BolumProgramKodu(OsymSinavi.Yks));
        Assert.Null(modul.BolumProgramKodu(OsymSinavi.Dgs));
    }

    [Fact]
    public void DepodakiAyarModuluKapaliTutar()
    {
        var kok = new DirectoryInfo(AppContext.BaseDirectory);
        while (kok is not null && !File.Exists(Path.Combine(kok.FullName, "global.json"))) kok = kok.Parent;
        var ayar = new ConfigurationBuilder().AddJsonFile(Path.Combine(kok!.FullName, "src", "Intibak.Web", "appsettings.json")).Build();
        Assert.Equal("False", ayar[YazOkuluModulu.EtkinlikAnahtari]);
        Assert.Null(ayar["YazOkulu:BolumProgramKodu:Yks"]); // resmî kod bilinmiyor; uydurulmaz
    }

    private static IActionResult? Suz(IServiceProvider servisler)
    {
        var baglam = new ResourceExecutingContext(
            new ActionContext(new DefaultHttpContext { RequestServices = servisler }, new RouteData(), new ActionDescriptor()), [], []);
        new YazOkuluEtkinAttribute().OnResourceExecuting(baglam);
        return baglam.Result;
    }

    // ---- GANO ----

    [Fact]
    public async Task GanoYalnizcaKaynaktanGecerliDegerleGelir()
    {
        var iptal = TestContext.Current.CancellationToken;
        var zaman = new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Null(await YazOkuluBasvuruServisi.GanoOkuAsync(null, "231201001", iptal));
        Assert.Null(await YazOkuluBasvuruServisi.GanoOkuAsync(new Kaynak(_ => GanoSonucu.KaynakYok), "231201001", iptal));
        Assert.Null(await YazOkuluBasvuruServisi.GanoOkuAsync(new Kaynak(_ => GanoSonucu.Deger(4.01m, "Sentetik kaynak", zaman)), "231201001", iptal));
        Assert.Null(await YazOkuluBasvuruServisi.GanoOkuAsync(new Kaynak(_ => throw new HttpRequestException()), "231201001", iptal));
        Assert.Equal(3.25m, (await YazOkuluBasvuruServisi.GanoOkuAsync(new Kaynak(_ => GanoSonucu.Deger(3.25m, "Sentetik kaynak", zaman)), "231201001", iptal))?.Gano);
    }

    private sealed class Kaynak(Func<string, GanoSonucu> getir) : IOgrenciBilgiKaynagi
    {
        public Task<GanoSonucu> GanoGetirAsync(string ogrenciNo, CancellationToken iptal) => Task.FromResult(getir(ogrenciNo));
    }

    private sealed class BosDepo : IBelgeDeposu
    {
        public Task<(string DepoAdi, long Boyut, string Sha256)> KaydetAsync(Stream icerik, CancellationToken iptal = default) => throw new NotSupportedException();
        public Stream Ac(string depoAdi) => throw new NotSupportedException();
        public void Sil(string depoAdi) => throw new NotSupportedException();
    }
}
