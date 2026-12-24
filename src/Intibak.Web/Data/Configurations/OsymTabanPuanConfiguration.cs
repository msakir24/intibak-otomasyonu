using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class OsymTabanPuanTablosuConfiguration : IEntityTypeConfiguration<OsymTabanPuanTablosu>
{
    public void Configure(EntityTypeBuilder<OsymTabanPuanTablosu> builder)
    {
        builder.ToTable("OsymTabanPuanTablolari", t =>
        {
            t.HasCheckConstraint("CK_OsymTabanPuanTablolari_Sinav", $"[Sinav] IN ({EnumDegerleri.Listele<OsymSinavi>()})");
            t.HasCheckConstraint("CK_OsymTabanPuanTablolari_ProgramSayisi", "[ProgramSayisi] >= 1");
            t.HasCheckConstraint("CK_OsymTabanPuanTablolari_Sha256", "LEN([Sha256]) = 64");
        });

        builder.Property(p => p.Sinav).HasConversion<byte>();
        builder.Property(p => p.DosyaAdi).IsRequired().HasMaxLength(255);
        builder.Property(p => p.Sha256).IsRequired().HasMaxLength(64).IsFixedLength().IsUnicode(false);
        builder.Property(p => p.YuklenmeZamani).HasColumnType("datetime2");

        // Aynı yıl ve sınav için en fazla bir etkin tablo; eskileri etkin dışı saklanır.
        builder.HasIndex(p => new { p.Yil, p.Sinav }).IsUnique().HasFilter("[Etkin] = 1").HasDatabaseName("UX_OsymTabanPuanTablolari_TekEtkin");

        builder.HasOne<Kullanici>().WithMany().HasForeignKey(p => p.YukleyenKullaniciId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class OsymProgramPuaniConfiguration : IEntityTypeConfiguration<OsymProgramPuani>
{
    public void Configure(EntityTypeBuilder<OsymProgramPuani> builder)
    {
        builder.ToTable("OsymProgramPuanlari", t =>
        {
            t.HasCheckConstraint("CK_OsymProgramPuanlari_UniversiteTuru", $"[UniversiteTuru] IN ({EnumDegerleri.Listele<OsymUniversiteTuru>()})");
            t.HasCheckConstraint("CK_OsymProgramPuanlari_PuanTuru", $"[PuanTuru] IN ({EnumDegerleri.Listele<OsymPuanTuru>()})");
            t.HasCheckConstraint("CK_OsymProgramPuanlari_OgretimTuru", $"[OgretimTuru] IN ({EnumDegerleri.Listele<OsymOgretimTuru>()})");
            // Burs durumu vakıf programında zorunlu, diğerlerinde boştur.
            t.HasCheckConstraint("CK_OsymProgramPuanlari_BursDurumu",
                $"([UniversiteTuru] = {(byte)OsymUniversiteTuru.Vakif} AND [BursDurumu] IS NOT NULL AND [BursDurumu] IN ({EnumDegerleri.Listele<OsymBursDurumu>()})) OR " +
                $"([UniversiteTuru] <> {(byte)OsymUniversiteTuru.Vakif} AND [BursDurumu] IS NULL)");
            t.HasCheckConstraint("CK_OsymProgramPuanlari_EnKucukPuan", "[EnKucukPuan] IS NULL OR [EnKucukPuan] > 0");
        });

        builder.Property(p => p.ProgramKodu).IsRequired().HasMaxLength(OsymTabanPuanCsv.KodEnUzun);
        builder.Property(p => p.UniversiteAdi).IsRequired().HasMaxLength(OsymTabanPuanCsv.AdEnUzun);
        builder.Property(p => p.BirimAdi).HasMaxLength(OsymTabanPuanCsv.AdEnUzun);
        builder.Property(p => p.ProgramAdi).IsRequired().HasMaxLength(OsymTabanPuanCsv.AdEnUzun);
        builder.Property(p => p.UniversiteTuru).HasConversion<byte>();
        builder.Property(p => p.PuanTuru).HasConversion<byte>();
        builder.Property(p => p.OgretimTuru).HasConversion<byte>();
        builder.Property(p => p.BursDurumu).HasConversion<byte?>();
        builder.Property(p => p.EnKucukPuan).HasPrecision(OsymTabanPuanCsv.PuanToplamBasamak, OsymTabanPuanCsv.PuanOndalikBasamak);

        builder.HasIndex(p => new { p.TabloId, p.ProgramKodu }).IsUnique();

        // Tablo silinmez, etkin dışı bırakılır.
        builder.HasOne(p => p.Tablo).WithMany(t => t.Programlar).HasForeignKey(p => p.TabloId).OnDelete(DeleteBehavior.Restrict);
    }
}
