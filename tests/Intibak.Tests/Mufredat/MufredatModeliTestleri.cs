using Intibak.Web.Data;
using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Intibak.Tests.Mufredat;

/// <summary>
/// Müfredat tablolarının EF modeli: benzersizlik, ayrı kredi/AKTS sütunları, CHECK kısıtları ve havuz ilişkileri.
/// Veritabanına bağlanılmaz; bağlantı dizesi geçersiz bir yer tutucudur ve model yalnızca bellekte kurulur.
/// Migration'lar bu modelden üretildiği için buradaki kurallar veritabanındaki kısıtlarla aynıdır.
/// </summary>
public sealed class MufredatModeliTestleri : IDisposable
{
    private readonly IntibakDbContext _db = new(new DbContextOptionsBuilder<IntibakDbContext>()
        .UseSqlServer("Server=veritabani-yok.invalid;Database=Yok").Options);

    public void Dispose() => _db.Dispose();

    // CHECK kısıtları ve sütun ayrıntıları tasarım zamanı modelinde, tür eşlemeleri çalışma zamanı modelindedir.
    private IModel TasarimModeli => _db.GetService<IDesignTimeModel>().Model;

    private IEntityType Varlik<T>() => TasarimModeli.FindEntityType(typeof(T))!;

    private string Kisit<T>(string ad) =>
        Assert.Single(Varlik<T>().GetCheckConstraints(), k => k.Name == ad).Sql;

    [Fact]
    public void DersKoduMufredatIcindeBenzersizdir()
    {
        var indeks = Assert.Single(Varlik<Ders>().GetIndexes(), i => i.IsUnique && i.Properties.Any(p => p.Name == nameof(Ders.Kod)));
        Assert.Equal([nameof(Ders.MufredatId), nameof(Ders.Kod)], indeks.Properties.Select(p => p.Name));
    }

    [Fact]
    public void YerelKrediVeAktsAyriSutunlardir()
    {
        var ders = _db.Model.FindEntityType(typeof(Ders))!;
        var kredi = ders.FindProperty(nameof(Ders.Kredi))!;
        var akts = ders.FindProperty(nameof(Ders.Akts))!;

        Assert.NotEqual(kredi.GetColumnName(), akts.GetColumnName());
        Assert.Equal("decimal(5,2)", kredi.GetRelationalTypeMapping().StoreType); // 3,5 ve 12,5 gibi kesirli krediler
        Assert.Equal("decimal(5,2)", akts.GetRelationalTypeMapping().StoreType);
        Assert.Contains("[Kredi] >= 0", Kisit<Ders>("CK_Dersler_Kredi_Negatif"));
        Assert.Contains("[Akts] >= 0", Kisit<Ders>("CK_Dersler_Akts_Negatif"));
    }

    [Fact]
    public void YariyilBirIleSekizArasindaDogrulanir()
    {
        Assert.Equal("[Yariyil] IS NULL OR [Yariyil] BETWEEN 1 AND 8", Kisit<Ders>("CK_Dersler_Yariyil"));
        Assert.Equal("[Yariyil] BETWEEN 1 AND 8", Kisit<HavuzSecimKurali>("CK_HavuzSecimKurallari_Yariyil"));
    }

    [Fact]
    public void ZorunluVeSecmeliAyrimi()
    {
        Assert.Equal("[Tur] IN (1, 2, 3)", Kisit<Ders>("CK_Dersler_Tur"));
        // Yarıyılı yalnızca seçmeli ders boş bırakabilir; zorunlu ve ortak zorunlu dersin yarıyılı vardır.
        Assert.Equal($"[Tur] = {(byte)DersTuru.Secmeli} OR [Yariyil] IS NOT NULL", Kisit<Ders>("CK_Dersler_Yariyil_SecmeliDisi"));
    }

    [Fact]
    public void IcerikDurumuVeriTabanindaTutarliTutulur()
    {
        var sql = Kisit<Ders>("CK_Dersler_IcerikTutarliligi");
        Assert.Contains("[IcerikDurumu] = 1 AND [Icerik] IS NULL AND [IcerikKaynagi] IS NULL AND [IcerikAlinmaZamani] IS NULL", sql);
        Assert.Contains("[IcerikDurumu] IN (2, 3) AND [Icerik] IS NOT NULL", sql);
        Assert.Contains("[IcerikDurumu] = 4 AND [Icerik] IS NULL AND [IcerikKaynagi] IS NOT NULL", sql);
        Assert.Equal("[IcerikDurumu] IN (1, 2, 3, 4)", Kisit<Ders>("CK_Dersler_IcerikDurumu"));

        var durum = Varlik<Ders>().FindProperty(nameof(Ders.IcerikDurumu))!;
        Assert.Equal(IcerikDurumu.Alinmadi, durum.GetDefaultValue()); // mevcut ve yeni satırlar "alınmadı" başlar
    }

    [Fact]
    public void SecmeliHavuzGercekDerstenAyriTutulur_KodsuzKontenjanDersDegildir()
    {
        // Havuz ayrı tablodadır; havuz ile ders arasında çoktan çoğa bağlantı vardır (HavuzDersleri).
        Assert.Equal("SecmeliHavuzlar", Varlik<SecmeliHavuz>().GetTableName());
        var baglanti = Varlik<HavuzDersi>();
        Assert.Equal([nameof(HavuzDersi.SecmeliHavuzId), nameof(HavuzDersi.DersId)],
            baglanti.FindPrimaryKey()!.Properties.Select(p => p.Name));

        // "5. YARIYIL TEKNİK SEÇMELİ DERS" gibi kodsuz kontenjan bir ders değil, havuzun seçim kuralıdır:
        // seçim sayısı ve yuva kredi/AKTS'si HavuzSecimKurallari tablosundadır, Dersler tablosunda değil.
        var kural = Varlik<HavuzSecimKurali>();
        Assert.Equal("HavuzSecimKurallari", kural.GetTableName());
        Assert.NotNull(kural.FindProperty(nameof(HavuzSecimKurali.SecimSayisi)));
        Assert.NotNull(kural.FindProperty(nameof(HavuzSecimKurali.YuvaKredisi)));
        Assert.NotNull(kural.FindProperty(nameof(HavuzSecimKurali.YuvaAkts)));
        Assert.Null(Varlik<Ders>().FindProperty("SecimSayisi"));
    }

    [Fact]
    public void HavuzIliskilerininSilmeDavranisi()
    {
        var baglanti = Varlik<HavuzDersi>().GetForeignKeys().ToDictionary(f => f.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Cascade, baglanti[typeof(SecmeliHavuz)].DeleteBehavior); // yalnızca bağlantı satırı silinir
        Assert.Equal(DeleteBehavior.Cascade, baglanti[typeof(Ders)].DeleteBehavior);

        var havuzMufredat = Assert.Single(Varlik<SecmeliHavuz>().GetForeignKeys(), f => f.PrincipalEntityType.ClrType == typeof(Intibak.Web.Domain.Mufredat));
        Assert.Equal(DeleteBehavior.Restrict, havuzMufredat.DeleteBehavior); // kullanımdaki müfredat silinemez
    }

    [Fact]
    public void KaynakFarkiDersinAlaniBasinaKarsiKaynaktanBirKezKaydedilir()
    {
        var fark = Varlik<DersKaynakFarki>();
        var indeks = Assert.Single(fark.GetIndexes(), i => i.IsUnique);
        Assert.Equal([nameof(DersKaynakFarki.DersId), nameof(DersKaynakFarki.Alan), nameof(DersKaynakFarki.KarsiKaynak)],
            indeks.Properties.Select(p => p.Name));
        Assert.Equal("[EsasDeger] <> [KarsiDeger]", Assert.Single(fark.GetCheckConstraints(), k => k.Name == "CK_DersKaynakFarklari_FarkliDeger").Sql);
        Assert.Equal(DeleteBehavior.Cascade, Assert.Single(fark.GetForeignKeys()).DeleteBehavior);

        // Esas ve karşı kaynağın değerleri ayrı sütunlardadır; biri diğerinin üzerine yazılmaz.
        Assert.False(fark.FindProperty(nameof(DersKaynakFarki.EsasDeger))!.IsNullable);
        Assert.False(fark.FindProperty(nameof(DersKaynakFarki.KarsiDeger))!.IsNullable);
    }

    [Fact]
    public void TeorikVeUygulamaSaatiAyriVeIstegeBaglidir()
    {
        var ders = Varlik<Ders>();
        Assert.True(ders.FindProperty(nameof(Ders.TeorikSaat))!.IsNullable);
        Assert.True(ders.FindProperty(nameof(Ders.UygulamaSaat))!.IsNullable);
    }
}
