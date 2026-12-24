using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class OgretimDiliConfiguration : IEntityTypeConfiguration<OgretimDili>
{
    public void Configure(EntityTypeBuilder<OgretimDili> builder)
    {
        builder.ToTable("OgretimDilleri");

        builder.Property(d => d.Ad)
            .IsRequired()
            .HasMaxLength(50);

        builder.HasIndex(d => d.Ad).IsUnique();

        // Ortak referans kayıtları (müfredat verisi değildir). Sabit kimlikler, migration geçmişi sayesinde
        // yalnızca bir kez eklenir.
        builder.HasData(
            new OgretimDili { Id = 1, Ad = "Türkçe" },
            new OgretimDili { Id = 2, Ad = "İngilizce" });
    }
}
