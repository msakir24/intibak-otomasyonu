using Intibak.Web.Data;
using Intibak.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Tests.MufredatYonetimi;

/// <summary>
/// Servis sorgularının SQL'e çevrilebildiğini ve gereksiz sütun okumadığını denetler. <c>ToQueryString</c> yalnızca SQL
/// metnini üretir; hiçbir bağlantı açılmaz ve veritabanına ulaşılmaz (bağlantı dizesi geçersiz bir ad gösterir).
/// </summary>
public class MufredatYonetimiSorguTestleri
{
    private static IntibakDbContext Baglam() => new(new DbContextOptionsBuilder<IntibakDbContext>()
        .UseSqlServer("Server=veritabani-yok.invalid;Database=Yok").Options);

    [Fact]
    public void ListeSorgusuTekSorguylaDersVeHavuzSayilariniAlir()
    {
        using var db = Baglam();

        var sql = MufredatYonetimiServisi.ListeSorgusu(db).ToQueryString();

        Assert.Contains("[Mufredatlar]", sql);
        Assert.Contains("COUNT(", sql);
        Assert.Contains("[Dersler]", sql);
        Assert.Contains("[SecmeliHavuzlar]", sql);
    }

    [Fact]
    public void DersSorgusuIcerikMetniniOkumaz()
    {
        using var db = Baglam();

        var sql = MufredatYonetimiServisi.DersSorgusu(db, 5).ToQueryString();

        Assert.DoesNotContain("[Icerik]", sql);
        Assert.DoesNotContain("IcerikKaynagi", sql);
        Assert.Contains("[IcerikDurumu]", sql);
        Assert.Contains("DECLARE @mufredatId int = 5", sql);
        Assert.Contains("[MufredatId] = @mufredatId", sql);
    }

    [Fact]
    public void MufredatSorgusuYalnizcaIstenenKimligiGetirir()
    {
        using var db = Baglam();

        var sql = MufredatYonetimiServisi.MufredatSorgusu(db, 7).ToQueryString();

        Assert.Contains("DECLARE @id int = 7", sql);
        Assert.Contains("[Id] = @id", sql);
        Assert.Contains("[ProgramAkts]", sql);
    }

    [Fact]
    public void YazOkuluSorgusuMufredatinDerslerineBaglanir()
    {
        using var db = Baglam();

        var sql = MufredatYonetimiServisi.YazOkuluSorgusu(db, 7).ToQueryString();

        Assert.Contains("[DersYazOkuluDurumlari]", sql);
        Assert.Contains("[Dersler]", sql);
        Assert.Contains("DECLARE @mufredatId int = 7", sql);
        Assert.Contains("[MufredatId] = @mufredatId", sql);
    }
}
