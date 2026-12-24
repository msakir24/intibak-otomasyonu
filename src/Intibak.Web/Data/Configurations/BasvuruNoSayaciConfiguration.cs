using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class BasvuruNoSayaciConfiguration : IEntityTypeConfiguration<BasvuruNoSayaci>
{
    public void Configure(EntityTypeBuilder<BasvuruNoSayaci> builder)
    {
        builder.ToTable("BasvuruNoSayaclari", t =>
        {
            t.HasCheckConstraint("CK_BasvuruNoSayaclari_SonSira", "[SonSira] >= 1");
        });

        builder.HasKey(s => s.Yil);
        builder.Property(s => s.Yil).ValueGeneratedNever();
    }
}
