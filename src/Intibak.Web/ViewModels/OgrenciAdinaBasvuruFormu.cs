using Intibak.Web.Domain;

namespace Intibak.Web.ViewModels;

public sealed class OgrenciAdinaBasvuruFormu
{
    public DateOnly? Tarih { get; set; }
    public string? Sayi { get; set; }
    public List<OgrenciAdinaBasvuruSatiri> Ogrenciler { get; set; } = [];
}

public sealed class OgrenciAdinaBasvuruSatiri
{
    public string? OgrenciNo { get; set; }
    public string? GeldigiUniversite { get; set; }
    public string? GeldigiFakulteProgram { get; set; }
    public IFormFile? Dilekce { get; set; }
    public IFormFile? Transkript { get; set; }
    public List<IFormFile> Icerikler { get; set; } = [];
    public List<IFormFile> OnayliIcerikler { get; set; } = [];
    public MuafiyetTalebiTuru? TalepTuru { get; set; }
    public string? TalepGerekcesi { get; set; }
    public List<OgrenciAdinaDersFormu> Dersler { get; set; } = [];
    public bool BelgelerDogrulandi { get; set; }
}

public sealed class OgrenciAdinaDersFormu : DersFormu
{
    public bool MuafiyetIsteniyor { get; set; }
}
