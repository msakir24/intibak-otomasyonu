using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class HavuzDersiConfiguration : IEntityTypeConfiguration<HavuzDersi>
{
    public void Configure(EntityTypeBuilder<HavuzDersi> builder)
    {
        builder.ToTable("HavuzDersleri");

        // Bileşik anahtar: aynı havuz-ders bağlantısı ikinci kez eklenemez.
        builder.HasKey(hd => new { hd.SecmeliHavuzId, hd.DersId });

        // Bağlantı satırı yalnızca iki tarafı birbirine bağlar; havuz ya da ders silinince birlikte silinir.
        builder.HasOne(hd => hd.SecmeliHavuz)
            .WithMany(h => h.HavuzDersleri)
            .HasForeignKey(hd => hd.SecmeliHavuzId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(hd => hd.Ders)
            .WithMany(d => d.HavuzDersleri)
            .HasForeignKey(hd => hd.DersId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
