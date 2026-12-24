using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class DonemConfiguration : IEntityTypeConfiguration<Donem>
{
    public void Configure(EntityTypeBuilder<Donem> builder)
    {
        builder.ToTable("Donemler", t =>
        {
            t.HasCheckConstraint("CK_Donemler_Tur", $"[Tur] IN ({(byte)DonemTuru.Guz}, {(byte)DonemTuru.Bahar})");
        });

        builder.Property(d => d.Tur).HasConversion<byte>();

        // Aynı akademik yılın aynı dönemi bir kez bulunur.
        builder.HasIndex(d => new { d.AkademikYil, d.Tur }).IsUnique();
    }
}
