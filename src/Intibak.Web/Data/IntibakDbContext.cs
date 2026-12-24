using Intibak.Web.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Data;

/// <summary>
/// Uygulamanın veritabanı bağlamı. Tablo, ilişki, indeks ve kısıt ayarları
/// Data/Configurations altındaki IEntityTypeConfiguration sınıflarındadır (Fluent API).
/// Kimlik tabloları (kullanıcılar, roller) aynı veritabanındadır; IdentityDbContext bunları ekler.
/// </summary>
public class IntibakDbContext(DbContextOptions<IntibakDbContext> options) : IdentityDbContext<Kullanici>(options)
{
    public DbSet<Mufredat> Mufredatlar => Set<Mufredat>();
    public DbSet<OgretimDili> OgretimDilleri => Set<OgretimDili>();
    public DbSet<HavuzTuru> HavuzTurleri => Set<HavuzTuru>();
    public DbSet<Ders> Dersler => Set<Ders>();
    public DbSet<SecmeliHavuz> SecmeliHavuzlar => Set<SecmeliHavuz>();
    public DbSet<HavuzDersi> HavuzDersleri => Set<HavuzDersi>();
    public DbSet<HavuzSecimKurali> HavuzSecimKurallari => Set<HavuzSecimKurali>();
    public DbSet<DersYazOkuluDurumu> DersYazOkuluDurumlari => Set<DersYazOkuluDurumu>();
    public DbSet<DersKaynakFarki> DersKaynakFarklari => Set<DersKaynakFarki>();
    public DbSet<OgrenciProfili> OgrenciProfilleri => Set<OgrenciProfili>();
    public DbSet<KaydaUygunOgrenci> KaydaUygunOgrenciler => Set<KaydaUygunOgrenci>();
    public DbSet<GelenYazi> GelenYazilar => Set<GelenYazi>();
    public DbSet<UstYazi> UstYazilar => Set<UstYazi>();
    public DbSet<BelgeAyari> BelgeAyarlari => Set<BelgeAyari>();
    public DbSet<Donem> Donemler => Set<Donem>();
    public DbSet<MuafiyetBasvurusu> MuafiyetBasvurulari => Set<MuafiyetBasvurusu>();
    public DbSet<BasvuruNoSayaci> BasvuruNoSayaclari => Set<BasvuruNoSayaci>();
    public DbSet<Belge> Belgeler => Set<Belge>();
    public DbSet<TranskriptDersi> TranskriptDersleri => Set<TranskriptDersi>();
    public DbSet<Eslestirme> Eslestirmeler => Set<Eslestirme>();
    public DbSet<EslestirmeKaynagi> EslestirmeKaynaklari => Set<EslestirmeKaynagi>();
    public DbSet<EslestirmeHedefi> EslestirmeHedefleri => Set<EslestirmeHedefi>();
    public DbSet<IslemKaydi> IslemKayitlari => Set<IslemKaydi>();

    // Yaz okulu (AŞ7). Modül "YazOkulu:Etkin" ile açılana kadar bu tablolara hiçbir sorgu gönderilmez.
    public DbSet<YazOkuluDonemi> YazOkuluDonemleri => Set<YazOkuluDonemi>();
    public DbSet<YazOkuluBasvurusu> YazOkuluBasvurulari => Set<YazOkuluBasvurusu>();
    public DbSet<YazOkuluDersKarti> YazOkuluDersKartlari => Set<YazOkuluDersKarti>();
    public DbSet<YazOkuluBelgesi> YazOkuluBelgeleri => Set<YazOkuluBelgesi>();
    public DbSet<YazOkuluNoSayaci> YazOkuluNoSayaclari => Set<YazOkuluNoSayaci>();
    public DbSet<OsymTabanPuanTablosu> OsymTabanPuanTablolari => Set<OsymTabanPuanTablosu>();
    public DbSet<OsymProgramPuani> OsymProgramPuanlari => Set<OsymProgramPuani>();

    // İşlem kaydı yalnızca eklenir (IslemKaydiKorumasi). Diğer SaveChanges aşırı yüklemeleri bu ikisine yönlenir.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        IslemKaydiKorumasi.Denetle(ChangeTracker);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        IslemKaydiKorumasi.Denetle(ChangeTracker);
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Veritabanı varsayılanı yalnızca veritabanını EF oluşturursa uygulanır. Her metin sütununa harmanlamayı
        // açıkça yazmak, benzersiz indekslerin ve Türkçe karşılaştırmaların her sunucuda aynı çalışmasını sağlar.
        configurationBuilder.Properties<string>().UseCollation("Turkish_CI_AS");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Identity tablolarının anahtar, indeks ve ilişkileri; kendi yapılandırmalarımızdan önce gelmeli.
        base.OnModelCreating(modelBuilder);

        // Sunucu harmanlamasıyla aynı; veritabanı başka bir sunucuda oluşturulsa da Türkçe sıralama ve
        // büyük/küçük harf duyarsız karşılaştırma (ör. benzersiz dil adları) korunur.
        modelBuilder.UseCollation("Turkish_CI_AS");

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IntibakDbContext).Assembly);
    }
}
