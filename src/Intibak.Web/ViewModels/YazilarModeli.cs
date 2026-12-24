using Intibak.Web.Domain;

namespace Intibak.Web.ViewModels;

public record YaziTalebi(int Id, string No, string OgrenciNo, string Ad, BasvuruDurumu Durum,
    byte[] Surum, GelenYazi? Gelen, int? UstId);
public record UstYaziOzeti(int Id, DateOnly Tarih, DateTime? Gonderildi, int EkSayisi);
public record YazilarModeli(int Donem, string Ad, DateOnly Bugun, IReadOnlyList<YaziTalebi> Talepler,
    IReadOnlyList<UstYaziOzeti> UstYazilar, GelenYazi? Duzenlenen, bool Arsiv = false);
