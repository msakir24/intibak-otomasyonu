using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class KullaniciConfiguration : IEntityTypeConfiguration<Kullanici>
{
    public void Configure(EntityTypeBuilder<Kullanici> builder)
    {
        // Tablo adları Identity'nin varsayılanlarıdır (AspNetUsers, AspNetRoles, ...).
        builder.Property(k => k.AdSoyad)
            .IsRequired()
            .HasMaxLength(150);
    }
}

