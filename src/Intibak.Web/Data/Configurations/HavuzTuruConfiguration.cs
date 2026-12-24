using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class HavuzTuruConfiguration : IEntityTypeConfiguration<HavuzTuru>
{
    public void Configure(EntityTypeBuilder<HavuzTuru> builder)
    {
        builder.ToTable("HavuzTurleri");

        builder.Property(t => t.Ad)
            .IsRequired()
            .HasMaxLength(50);

        builder.HasIndex(t => t.Ad).IsUnique();

        // Ortak referans kayıtları (müfredat verisi değildir).
        builder.HasData(
            new HavuzTuru { Id = 1, Ad = "Teknik" },
            new HavuzTuru { Id = 2, Ad = "Sosyal" });
    }
}
