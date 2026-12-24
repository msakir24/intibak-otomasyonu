using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class EslestirmeKaynagiConfiguration : IEntityTypeConfiguration<EslestirmeKaynagi>
{
    public void Configure(EntityTypeBuilder<EslestirmeKaynagi> builder)
    {
        builder.ToTable("EslestirmeKaynaklari");
        builder.HasKey(k => new { k.EslestirmeId, k.TranskriptDersiId });

        // Kaynak satırı, eşleştirmesiyle aynı başvuruya aittir: (BasvuruId, EslestirmeId) → Eslestirmeler (BasvuruId, Id).
        // Eşleştirme silinince kaynak satırları da silinir.
        builder.HasOne(k => k.Eslestirme)
            .WithMany(e => e.Kaynaklar)
            .HasForeignKey(k => new { k.BasvuruId, k.EslestirmeId })
            .HasPrincipalKey(e => new { e.BasvuruId, e.Id })
            .OnDelete(DeleteBehavior.Cascade);

        // Kaynak transkript dersi de aynı başvurunundur: (BasvuruId, TranskriptDersiId) → TranskriptDersleri (BasvuruId, Id).
        builder.HasOne(k => k.TranskriptDersi)
            .WithMany()
            .HasForeignKey(k => new { k.BasvuruId, k.TranskriptDersiId })
            .HasPrincipalKey(d => new { d.BasvuruId, d.Id })
            .OnDelete(DeleteBehavior.NoAction);

        // Bir transkript dersi başvuruda yalnızca bir eşleştirmede kullanılır.
        builder.HasIndex(k => new { k.BasvuruId, k.TranskriptDersiId })
            .IsUnique()
            .HasDatabaseName("UX_EslestirmeKaynaklari_TranskriptDersi");
    }
}
