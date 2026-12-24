namespace Intibak.Web.Domain;

public class GelenYazi
{
    public int Id { get; set; }
    public int DonemId { get; set; }
    public required string Sayi { get; set; }
    public DateOnly Tarih { get; set; }
    public byte[] Surum { get; set; } = null!;
    public DateTime Guncellendi { get; set; }
    public ICollection<MuafiyetBasvurusu> Basvurular { get; set; } = [];
}

public class UstYazi
{
    public int Id { get; set; }
    public int DonemId { get; set; }
    public DateOnly Tarih { get; set; }
    public DateOnly Toplanti { get; set; }
    public TimeOnly Saat { get; set; }
    public DateTime? Gonderildi { get; set; }
    public byte[] Pdf { get; set; } = [];
    public byte[] Surum { get; set; } = null!;
    public ICollection<MuafiyetBasvurusu> Basvurular { get; set; } = [];
}
