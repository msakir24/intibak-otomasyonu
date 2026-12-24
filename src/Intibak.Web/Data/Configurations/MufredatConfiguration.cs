using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class MufredatConfiguration : IEntityTypeConfiguration<Mufredat>
{
    public void Configure(EntityTypeBuilder<Mufredat> builder)
    {
        builder.ToTable("Mufredatlar", t =>
            t.HasCheckConstraint("CK_Mufredatlar_ProgramAkts", "[ProgramAkts] IS NULL OR [ProgramAkts] > 0"));

        // %50 muafiyet sınırının tabanı (Md. 14); bölüm başkanı girer.
        builder.Property(m => m.ProgramAkts).HasPrecision(5, 2);

        builder.Property(m => m.Ad)
            .IsRequired()
            .HasMaxLength(200);

        // Ad müfredatın sürümünü tanımlar (ör. senato kararı). Aynı dosya iki kez aktarılırsa ikinci aktarım mükerrer
        // müfredat oluşturmaz; aynı anda çalışan iki aktarımı da veritabanı engeller.
        builder.HasIndex(m => m.Ad)
            .IsUnique()
            .HasDatabaseName("UX_Mufredatlar_Ad");

        builder.Property(m => m.Gecerli)
            .HasDefaultValue(false);

        // Değer uygulamada atanmazsa veritabanı UTC anı yazar. Okurken Kind=Utc olarak işaretlenir.
        builder.Property(m => m.OlusturulmaZamani)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        // Tek güncel müfredat (Yönerge Md. 27): Gecerli = 1 olan en fazla bir satır olabilir.
        builder.HasIndex(m => m.Gecerli)
            .IsUnique()
            .HasFilter("[Gecerli] = 1")
            .HasDatabaseName("UX_Mufredatlar_TekGecerli");
    }
}
