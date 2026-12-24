using Intibak.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class RolConfiguration : IEntityTypeConfiguration<IdentityRole>
{
    public void Configure(EntityTypeBuilder<IdentityRole> builder)
    {
        // Roller sabittir. Kimlik ve eşzamanlılık damgası sabit verilir ki migration her seferinde değişmesin.
        // Normalleştirilmiş ad, Identity'nin varsayılan normalleştiricisiyle (ToUpperInvariant) aynıdır.
        builder.HasData(Roller.Tumu.Select((ad, i) => new IdentityRole
        {
            Id = $"rol-{i + 1}",
            Name = ad,
            NormalizedName = ad.ToUpperInvariant(),
            ConcurrencyStamp = $"rol-{i + 1}",
        }));
    }
}
