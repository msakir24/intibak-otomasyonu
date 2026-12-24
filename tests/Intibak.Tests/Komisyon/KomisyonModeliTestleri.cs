using Intibak.Web.Data;
using Intibak.Web.Data.Configurations;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Intibak.Tests.Komisyon;

/// <summary>
/// Değerlendirme tablolarının EF modeli (B6.4) ve işlem kaydının uygulama düzeyindeki korunması. Veritabanına
/// bağlanılmaz; bağlantı dizesi geçersiz bir yer tutucudur. Migration'lar bu modelden üretilir; yalnızca K14 yabancı
/// anahtarı modelde yoktur (migration'da elle yazılmıştır).
/// </summary>
public sealed class KomisyonModeliTestleri : IDisposable
{
    private readonly IntibakDbContext _db = new(new DbContextOptionsBuilder<IntibakDbContext>()
        .UseSqlServer("Server=veritabani-yok.invalid;Database=Yok").Options);

    public void Dispose() => _db.Dispose();

    private IModel TasarimModeli => _db.GetService<IDesignTimeModel>().Model;

    private IEntityType Varlik<T>() => TasarimModeli.FindEntityType(typeof(T))!;

    private string Kisit<T>(string ad) => Assert.Single(Varlik<T>().GetCheckConstraints(), k => k.Name == ad).Sql;

    private IForeignKey Fk<TBagimli, TAsil>(params string[] ozellikler) => Assert.Single(Varlik<TBagimli>().GetForeignKeys(),
        f => f.PrincipalEntityType.ClrType == typeof(TAsil) && f.Properties.Select(p => p.Name).SequenceEqual(ozellikler));

    private static IEnumerable<string> Adlar(IEnumerable<IReadOnlyProperty> ozellikler) => ozellikler.Select(p => p.Name);

    // ---- Bileşik yabancı anahtarlar: aynı başvuru ----

    [Fact]
    public void KaynakSatiriEslestirmesiyleAyniBasvurununDur()
    {
        var fk = Fk<EslestirmeKaynagi, Eslestirme>(nameof(EslestirmeKaynagi.BasvuruId), nameof(EslestirmeKaynagi.EslestirmeId));
        Assert.Equal([nameof(Eslestirme.BasvuruId), nameof(Eslestirme.Id)], Adlar(fk.PrincipalKey.Properties));
        Assert.Equal(DeleteBehavior.Cascade, fk.DeleteBehavior);
    }

    [Fact]
    public void KaynakTranskriptDersiAyniBasvurununDur()
    {
        var fk = Fk<EslestirmeKaynagi, TranskriptDersi>(nameof(EslestirmeKaynagi.BasvuruId), nameof(EslestirmeKaynagi.TranskriptDersiId));
        Assert.Equal([nameof(TranskriptDersi.BasvuruId), nameof(TranskriptDersi.Id)], Adlar(fk.PrincipalKey.Properties));
        Assert.Equal(DeleteBehavior.NoAction, fk.DeleteBehavior);
    }

    [Fact]
    public void HedefSatiriEslestirmesiyleAyniBasvurununVeMufredatinDersidir()
    {
        var eslestirme = Fk<EslestirmeHedefi, Eslestirme>(nameof(EslestirmeHedefi.BasvuruId), nameof(EslestirmeHedefi.EslestirmeId));
        Assert.Equal([nameof(Eslestirme.BasvuruId), nameof(Eslestirme.Id)], Adlar(eslestirme.PrincipalKey.Properties));
        Assert.Equal(DeleteBehavior.Cascade, eslestirme.DeleteBehavior);

        var ders = Fk<EslestirmeHedefi, Ders>(nameof(EslestirmeHedefi.MufredatId), nameof(EslestirmeHedefi.DersId));
        Assert.Equal([nameof(Ders.MufredatId), nameof(Ders.Id)], Adlar(ders.PrincipalKey.Properties));
        Assert.Equal(DeleteBehavior.NoAction, ders.DeleteBehavior);
    }

    [Fact]
    public void BasvuruMufredatiIliskisiModeldeYokturVeMufredatIdBosOlabilir()
    {
        // K14: Fluent API ile kurulursa MufredatId zorunlu olurdu; ilişki migration'da elle yazılmıştır.
        Assert.DoesNotContain(Varlik<EslestirmeHedefi>().GetForeignKeys(), f => f.PrincipalEntityType.ClrType == typeof(MuafiyetBasvurusu));
        Assert.True(Varlik<MuafiyetBasvurusu>().FindProperty(nameof(MuafiyetBasvurusu.MufredatId))!.IsNullable);
        Assert.Single(Varlik<MuafiyetBasvurusu>().GetKeys()); // yalnızca birincil anahtar
    }

    [Fact]
    public void EslestirmesiOlanBasvuruSilinmez() =>
        Assert.Equal(DeleteBehavior.Restrict, Fk<Eslestirme, MuafiyetBasvurusu>(nameof(Eslestirme.BasvuruId)).DeleteBehavior);

    // ---- Benzersizlik ----

    [Fact]
    public void DersBasvurudaYalnizcaBirEslestirmedeKullanilir()
    {
        var kaynak = Assert.Single(Varlik<EslestirmeKaynagi>().GetIndexes(), i => i.GetDatabaseName() == "UX_EslestirmeKaynaklari_TranskriptDersi");
        Assert.True(kaynak.IsUnique);
        Assert.Equal([nameof(EslestirmeKaynagi.BasvuruId), nameof(EslestirmeKaynagi.TranskriptDersiId)], Adlar(kaynak.Properties));

        var hedef = Assert.Single(Varlik<EslestirmeHedefi>().GetIndexes(), i => i.GetDatabaseName() == "UX_EslestirmeHedefleri_Ders");
        Assert.True(hedef.IsUnique);
        Assert.Equal([nameof(EslestirmeHedefi.BasvuruId), nameof(EslestirmeHedefi.DersId)], Adlar(hedef.Properties));
    }

    // ---- CHECK kısıtları ----

    [Fact]
    public void KararVeSiraDogrulanir()
    {
        Assert.Equal("[Karar] IS NULL OR [Karar] IN (1, 2, 3, 4, 5, 6, 7)", Kisit<Eslestirme>("CK_Eslestirmeler_Karar"));
        Assert.Equal("[Sira] >= 1", Kisit<Eslestirme>("CK_Eslestirmeler_Sira"));
    }

    [Fact]
    public void TranskriptHaftalikSaatiBosOlabilirVeEnAzBirdir() // R8: tinyint NULL, 0 kabul edilmez
    {
        var saat = Varlik<TranskriptDersi>().FindProperty(nameof(TranskriptDersi.HaftalikSaat))!;
        Assert.True(saat.IsNullable);
        Assert.Equal(typeof(byte?), saat.ClrType);
        Assert.Equal("tinyint", saat.GetColumnType());
        Assert.Equal("[HaftalikSaat] IS NULL OR [HaftalikSaat] >= 1", Kisit<TranskriptDersi>("CK_TranskriptDersleri_HaftalikSaat"));
    }

    [Fact]
    public void KararSonucuAlanlariBirlikteVeDurumlaTutarlidir()
    {
        var sql = Kisit<MuafiyetBasvurusu>("CK_MuafiyetBasvurulari_KararSonucu");
        Assert.Contains("[Durum] NOT IN (4, 5, 6)", sql);
        Assert.Contains("[Durum] IN (4, 5, 6)", sql);
        Assert.Equal("[IntibakSinifi] IS NULL OR [IntibakSinifi] BETWEEN 1 AND 4", Kisit<MuafiyetBasvurusu>("CK_MuafiyetBasvurulari_IntibakSinifi"));
        Assert.Equal("[IntibakYariyili] IS NULL OR [IntibakYariyili] IN ([IntibakSinifi] * 2 - 1, [IntibakSinifi] * 2)",
            Kisit<MuafiyetBasvurusu>("CK_MuafiyetBasvurulari_IntibakYariyili"));
        Assert.Contains("[MuafAkts] > 120", Kisit<MuafiyetBasvurusu>("CK_MuafiyetBasvurulari_SinifElleGirildi"));
        Assert.Equal("[ProgramAkts] IS NULL OR [ProgramAkts] > 0", Kisit<Intibak.Web.Domain.Mufredat>("CK_Mufredatlar_ProgramAkts"));
    }

    [Fact]
    public void IslemKaydiTuruVeJsonAyrintisiDogrulanir()
    {
        Assert.Equal("[Tur] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37)", Kisit<IslemKaydi>("CK_IslemKayitlari_Tur"));
        Assert.Equal("ISJSON([Ayrinti]) = 1", Kisit<IslemKaydi>("CK_IslemKayitlari_Ayrinti"));
    }

    [Fact]
    public void IslemTuruCheckTumEnumDegerleriniKapsar()
    {
        // Enum'a yeni tür eklenip CHECK/migration unutulursa o türde kayıt yazılamaz; bu test bunu erkenden yakalar.
        var sql = Kisit<IslemKaydi>("CK_IslemKayitlari_Tur");
        var kisittakiler = System.Text.RegularExpressions.Regex.Matches(sql, @"\d+").Select(m => int.Parse(m.Value)).Order().ToArray();
        var enumdakiler = Enum.GetValues<IslemTuru>().Select(t => (int)t).Order().ToArray();

        Assert.Equal(enumdakiler, kisittakiler);
    }

    // ---- Eşzamanlılık, tetikleyiciler, harmanlama ----

    [Fact]
    public void BasvurudaRowversionVardir()
    {
        var surum = _db.Model.FindEntityType(typeof(MuafiyetBasvurusu))!.FindProperty(nameof(MuafiyetBasvurusu.SurumDamgasi))!;
        Assert.True(surum.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.OnAddOrUpdate, surum.ValueGenerated);
        Assert.Equal("rowversion", surum.GetRelationalTypeMapping().StoreType);
    }

    [Fact]
    public void IslemKaydiTetikleyicileriModeleBildirilmistir()
    {
        var tablo = StoreObjectIdentifier.Table("IslemKayitlari");
        Assert.Equal([IslemKaydiConfiguration.GuncellemeTetikleyicisi, IslemKaydiConfiguration.SilmeTetikleyicisi],
            Varlik<IslemKaydi>().GetDeclaredTriggers().Select(t => t.GetDatabaseName(tablo)).Order());
    }

    [Fact]
    public void YeniMetinSutunlariTurkceHarmanlamaKullanir()
    {
        foreach (var (tur, ozellik) in new[]
                 {
                     (typeof(IslemKaydi), nameof(IslemKaydi.KullaniciAdi)), (typeof(IslemKaydi), nameof(IslemKaydi.Ayrinti)),
                     (typeof(MuafiyetBasvurusu), nameof(MuafiyetBasvurusu.KomisyonNotu)),
                 })
        {
            Assert.Equal("Turkish_CI_AS", TasarimModeli.FindEntityType(tur)!.FindProperty(ozellik)!.GetCollation());
        }
        Assert.Equal(2000, Varlik<MuafiyetBasvurusu>().FindProperty(nameof(MuafiyetBasvurusu.KomisyonNotu))!.GetMaxLength());
    }

    // ---- İşlem kaydı yalnızca eklenir (uygulama düzeyi) ----

    private static IslemKaydi Kayit() => new()
    {
        Id = 1, KullaniciId = "p1", KullaniciAdi = "10001", Rol = "KomisyonUyesi", Tur = IslemTuru.KararGirildi, Ayrinti = "{}",
    };

    [Fact]
    public void YeniIslemKaydiEklenebilir()
    {
        _db.IslemKayitlari.Add(Kayit());
        IslemKaydiKorumasi.Denetle(_db.ChangeTracker);
    }

    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task IslemKaydiDegistirilemezVeSilinemez(EntityState durum)
    {
        _db.Entry(Kayit()).State = durum;

        var hata = Assert.Throws<InvalidOperationException>(() => IslemKaydiKorumasi.Denetle(_db.ChangeTracker));
        Assert.Equal("İşlem kaydı değiştirilemez ve silinemez.", hata.Message);
        // SaveChanges veritabanına gitmeden reddeder (bağlantı dizesi geçersiz; bağlanmaya çalışsaydı başka hata olurdu).
        Assert.Equal(hata.Message, Assert.Throws<InvalidOperationException>(() => _db.SaveChanges()).Message);
        Assert.Equal(hata.Message, (await Assert.ThrowsAsync<InvalidOperationException>(() => _db.SaveChangesAsync(TestContext.Current.CancellationToken))).Message);
    }
}
