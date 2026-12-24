using Intibak.Web.Domain;
using Intibak.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class HavuzSecimKuraliConfiguration : IEntityTypeConfiguration<HavuzSecimKurali>
{
    public void Configure(EntityTypeBuilder<HavuzSecimKurali> builder)
    {
        builder.ToTable("HavuzSecimKurallari", t =>
        {
            t.HasCheckConstraint("CK_HavuzSecimKurallari_Yariyil",
                $"[Yariyil] BETWEEN {MufredatKurallari.EnAzYariyil} AND {MufredatKurallari.EnFazlaYariyil}");
            t.HasCheckConstraint("CK_HavuzSecimKurallari_SecimSayisi", "[SecimSayisi] >= 1");
        });

        // Anlamları doğrulanana kadar yalnızca saklanır; kısıt ya da hesaplama yok.
        builder.Property(k => k.YuvaKredisi).HasPrecision(5, 2);
        builder.Property(k => k.YuvaAkts).HasPrecision(5, 2);

        // Seçim kuralı havuzun parçasıdır; havuz silinince kuralları da silinir.
        builder.HasOne(k => k.SecmeliHavuz)
            .WithMany(h => h.SecimKurallari)
            .HasForeignKey(k => k.SecmeliHavuzId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
