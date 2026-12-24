using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class EslestirmeConfiguration : IEntityTypeConfiguration<Eslestirme>
{
    public void Configure(EntityTypeBuilder<Eslestirme> builder)
    {
        builder.ToTable("Eslestirmeler", t =>
        {
            t.HasCheckConstraint("CK_Eslestirmeler_Karar",
                $"[Karar] IS NULL OR [Karar] IN ({string.Join(", ", Enum.GetValues<MuafiyetKarari>().Select(k => (byte)k))})");
            t.HasCheckConstraint("CK_Eslestirmeler_Sira", "[Sira] >= 1");
        });

        builder.Property(e => e.Karar).HasConversion<byte?>();

        // Gönderilmiş başvuru silinemez; eşleştirmesi olan başvuru da kendiliğinden silinmez.
        builder.HasOne(e => e.Basvuru)
            .WithMany(b => b.Eslestirmeler)
            .HasForeignKey(e => e.BasvuruId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
