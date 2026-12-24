using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public sealed class KaydaUygunOgrenciConfiguration : IEntityTypeConfiguration<KaydaUygunOgrenci>
{
    public void Configure(EntityTypeBuilder<KaydaUygunOgrenci> builder)
    {
        builder.HasKey(o => o.OgrenciNo);
        builder.Property(o => o.OgrenciNo).HasMaxLength(12).UseCollation("Latin1_General_100_BIN2");
        builder.Property(o => o.AdSoyad).HasMaxLength(150).IsRequired();
        builder.ToTable("KaydaUygunOgrenciler", tablo => tablo.HasCheckConstraint(
            "CK_KaydaUygunOgrenciler_OgrenciNo", "LEN([OgrenciNo]) BETWEEN 5 AND 12 AND [OgrenciNo] NOT LIKE N'%[^0-9]%'"));
        builder.Property(o => o.Eposta).HasMaxLength(254).UseCollation("Latin1_General_100_BIN2").IsRequired();
        builder.HasIndex(o => o.Eposta).IsUnique();
    }
}
