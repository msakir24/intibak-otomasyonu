using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class YazismaConfiguration : IEntityTypeConfiguration<GelenYazi>, IEntityTypeConfiguration<UstYazi>
{
    public void Configure(EntityTypeBuilder<GelenYazi> b)
    {
        b.Property(y => y.Sayi).HasMaxLength(80);
        b.HasIndex(y => new { y.DonemId, y.Sayi, y.Tarih }).IsUnique();
        b.Property(y => y.Surum).IsRowVersion();
        b.HasOne<Donem>().WithMany().HasForeignKey(y => y.DonemId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(y => y.Basvurular).WithOne(x => x.GelenYazi)
            .HasForeignKey(x => x.GelenYaziId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<UstYazi> b)
    {
        b.Property(y => y.Surum).IsRowVersion();
        b.HasOne<Donem>().WithMany().HasForeignKey(y => y.DonemId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(y => y.Basvurular).WithOne().HasForeignKey(x => x.UstYaziId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_UstYazilar_Tarih", "[Toplanti] <= [Tarih]"));
    }
}
