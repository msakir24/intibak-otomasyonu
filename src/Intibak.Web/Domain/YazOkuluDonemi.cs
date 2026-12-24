namespace Intibak.Web.Domain;

/// <summary>
/// Yaz okulu dönemi (Yönerge Md. 6, 20). Yaz dönemleri takvim yılıyla adlandırılır; bu yüzden akademik yılı tutan
/// <see cref="Donem"/>'den ayrıdır. Başvuru yalnızca açık dönemde yapılır ve aynı anda en fazla bir dönem açıktır.
/// Sonuçları yayınlanmış dönem arşivdir: yalnızca görüntülenir, sonuç listeleri yine üretilebilir.
/// </summary>
public class YazOkuluDonemi
{
    public int Id { get; set; }

    /// <summary>Yazın takvim yılı; <see cref="DersYazOkuluDurumu.Yil"/> ile aynı anlamdadır (2026–2027'nin yazı = 2027).</summary>
    public short Yil { get; set; }

    /// <summary>Başvuru alınıyor mu? Komisyon başkanı açar ve kapatır (Karar Y-8, geçici).</summary>
    public bool Acik { get; set; }

    /// <summary>Dönemin ilk açıldığı an (UTC).</summary>
    public DateTime AcilmaZamani { get; set; }

    /// <summary>Son kapatıldığı an (UTC); açık dönemde boştur.</summary>
    public DateTime? KapanmaZamani { get; set; }

    /// <summary>Sonuçların yayınlandığı an (UTC). Doluysa dönem arşivdir; yayın geri alınamaz.</summary>
    public DateTime? SonucYayinlanmaZamani { get; set; }

    public string? YayinlayanKullaniciId { get; set; }

    public byte[] SurumDamgasi { get; set; } = null!;

    public ICollection<YazOkuluBasvurusu> Basvurular { get; set; } = new List<YazOkuluBasvurusu>();
}
