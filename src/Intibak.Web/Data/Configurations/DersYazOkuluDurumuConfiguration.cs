using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Intibak.Web.Data.Configurations;

public class DersYazOkuluDurumuConfiguration : IEntityTypeConfiguration<DersYazOkuluDurumu>
{
    public void Configure(EntityTypeBuilder<DersYazOkuluDurumu> builder)
    {
        builder.ToTable("DersYazOkuluDurumlari", t =>
        {
            // Yalnızca Açılıyor/Açılmıyor saklanır; kayıt yoksa "Belirtilmedi" demektir.
            t.HasCheckConstraint("CK_DersYazOkuluDurumlari_Durum",
                $"[Durum] IN ({(byte)YazOkuluDurumu.Aciliyor}, {(byte)YazOkuluDurumu.Acilmiyor})");
        });

        builder.Property(y => y.Durum).HasConversion<byte>();

        // Bir ders için her yıla en fazla bir kayıt.
        builder.HasIndex(y => new { y.DersId, y.Yil }).IsUnique();

        // Durum kaydı dersin parçasıdır; ders silinince kayıtları da silinir.
        builder.HasOne(y => y.Ders)
            .WithMany(d => d.YazOkuluDurumlari)
            .HasForeignKey(y => y.DersId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
