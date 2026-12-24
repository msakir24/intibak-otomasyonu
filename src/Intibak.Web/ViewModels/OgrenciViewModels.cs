namespace Intibak.Web.ViewModels;

public record OgrenciOzetViewModel(string AdSoyad, string OgrenciNo);

public record IletiViewModel(string Gonderen, string Konu, string Ozet, DateOnly Tarih, bool Okundu);

public record DuyuruViewModel(DateOnly Tarih, string Baslik, string Metin);

public enum AdimDurumu
{
    Bilgi,
    Tamamlandi,
    Simdiki,
    Bekliyor
}

public record BasvuruAdimiViewModel(string Baslik, string Aciklama, AdimDurumu Durum);

public enum AnaSayfaDurumu
{
    BasvuruYok,
    Taslak,
    Gonderildi
}

public record BasvuruOzetViewModel(
    string BasvuruNo,
    string Donem,
    string TarihEtiketi,
    DateOnly Tarih);

public class AnaSayfaViewModel
{
    public required AnaSayfaDurumu Durum { get; init; }
    public BasvuruOzetViewModel? Basvuru { get; init; }
    public required IReadOnlyList<BasvuruAdimiViewModel> Adimlar { get; init; }
    public required IReadOnlyList<DuyuruViewModel> Duyurular { get; init; }
}

public record HazirlaniyorViewModel(string Baslik, string Aciklama, string Asama);

public record OgrenciBelgesiViewModel(int Id, string Ad, string Tur, string Kontrol, DateOnly YuklenmeTarihi);

public record BelgelerimViewModel(int? BasvuruId, string? BasvuruNo, bool Taslak,
    IReadOnlyList<OgrenciBelgesiViewModel> Belgeler);
