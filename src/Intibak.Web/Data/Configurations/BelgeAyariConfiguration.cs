using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public sealed class BelgeAyariConfiguration : IEntityTypeConfiguration<BelgeAyari>
{
    public void Configure(EntityTypeBuilder<BelgeAyari> builder)
    {
        builder.ToTable("BelgeAyarlari", t =>
        {
            t.HasCheckConstraint("CK_BelgeAyarlari_Tekil", $"[Id] = {BelgeAyari.TekilId}");
            t.HasCheckConstraint("CK_BelgeAyarlari_Icerik", "ISJSON([Icerik]) = 1");
        });
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Surum).IsRowVersion();
    }
}
