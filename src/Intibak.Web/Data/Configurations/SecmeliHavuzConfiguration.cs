using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class SecmeliHavuzConfiguration : IEntityTypeConfiguration<SecmeliHavuz>
{
    public void Configure(EntityTypeBuilder<SecmeliHavuz> builder)
    {
        builder.ToTable("SecmeliHavuzlar");

        builder.Property(h => h.Kod)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(h => h.Ad)
            .IsRequired()
            .HasMaxLength(150);

        builder.HasIndex(h => new { h.MufredatId, h.Kod }).IsUnique();

        // Kullanımdaki müfredat ya da havuz türü silinemez.
        builder.HasOne(h => h.Mufredat)
            .WithMany(m => m.SecmeliHavuzlar)
            .HasForeignKey(h => h.MufredatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(h => h.HavuzTuru)
            .WithMany(t => t.SecmeliHavuzlar)
            .HasForeignKey(h => h.HavuzTuruId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
