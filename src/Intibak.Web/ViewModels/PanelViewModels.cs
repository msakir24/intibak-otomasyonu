using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.Panel;

namespace Intibak.Web.ViewModels;

/// <summary>Bir dönemin gönderilmiş başvuru sayıları. Dönem kaydı yoksa (henüz başvuru gelmediyse) kimlik boştur.</summary>
public record DonemOzeti(int? DonemId, string Ad, int Toplam, int Yeni, int Inceleniyor, int KararHazir,
    int Yaklasan = 0, int Geciken = 0);

public record ArsivYili(string Ad, IReadOnlyList<DonemOzeti> Donemler);

/// <summary>Bölüm panelinin girişi: güncel dönem ve önceki dönemler (Md. 6).</summary>
public record DonemlerViewModel(DonemOzeti Guncel, IReadOnlyList<ArsivYili> Arsiv);

public record ListeSatiri(int Id, string BasvuruNo, string OgrenciNo, string AdSoyad, string GeldigiUniversite,
    DateTime? GonderilmeZamani, string Durum, string DurumSinifi, string? YaziSayisi = null, DateOnly? YaziTarihi = null,
    BasvuruSuresi? Sure = null);

public record DurumSecenegi(BasvuruDurumu Deger, string Ad);

/// <summary>Bir dönemin başvuru listesi (Md. 12, sadeleştirilmiş). <see cref="Toplam"/> süzgeçten önceki sayıdır.</summary>
public record BasvuruListesiViewModel(int DonemId, string DonemAdi, int Toplam, IReadOnlyList<ListeSatiri> Satirlar,
    string? Ara, BasvuruDurumu? Durum, IReadOnlyList<DurumSecenegi> Durumlar, BasvuruSureDurumu? Sure = null,
    bool Arsiv = false);

public record AyrintiDersi(string Kod, string Ad, string Kredi, string Akts, string HaftalikSaat, string Not, bool YabanciDil, bool TalepEdildi,
    string Talep, int? IcerikBelgeId, string? IcerikBelgeAdi);

public record AyrintiBelgesi(int Id, string Tur, string Ad, string Kontrol);

/// <summary>Komisyon eşleştirme kaydı için POST gövdesi. İstemciden yalnızca sürüm ve işlem girdileri alınır.</summary>
public sealed class EslestirmeFormu
{
    public string? SurumDamgasi { get; set; }
    public int? EslestirmeId { get; set; }
    public int[]? KaynakIdleri { get; set; }
    public int[]? HedefIdleri { get; set; }
    public MuafiyetKarari? Karar { get; set; }
}

public class KomisyonSurumFormu
{
    public string? SurumDamgasi { get; set; }
}

public sealed class KomisyonKararFormu : KomisyonSurumFormu
{
    public int EslestirmeId { get; set; }
    public MuafiyetKarari Karar { get; set; }
}

public sealed class KomisyonNotFormu : KomisyonSurumFormu
{
    public string? Not { get; set; }
}

public sealed class KomisyonTamamlamaFormu : KomisyonSurumFormu
{
    public byte? Sinif { get; set; }
    public byte? Yariyil { get; set; }
}

public sealed record KomisyonDersSecenegi(int Id, string Kod, string Ad, string Kredi, string Akts, byte? Yariyil);

public sealed record KomisyonEslestirmeSatiriViewModel(
    int Id,
    int Sira,
    IReadOnlyList<int> KaynakIdleri,
    IReadOnlyList<int> HedefIdleri,
    IReadOnlyList<KomisyonDersSecenegi> KaynakSecenekleri,
    IReadOnlyList<KomisyonDersSecenegi> HedefSecenekleri,
    MuafiyetKarari? Karar,
    string? NotOnerisi,
    IReadOnlyList<string> Uyarilar,
    string? SinirOnerisi);

public sealed record BasvuruDegerlendirmeViewModel(
    BasvuruAyrintisiViewModel Basvuru,
    string SurumDamgasi,
    bool DegerlendirmeAcik,
    bool YenidenAcmaAcik,
    string? MufredatAdi,
    decimal? ProgramAkts,
    IReadOnlyList<KomisyonDersSecenegi> YeniKaynakSecenekleri,
    IReadOnlyList<KomisyonDersSecenegi> YeniHedefSecenekleri,
    IReadOnlyList<KomisyonEslestirmeSatiriViewModel> Eslestirmeler,
    decimal MuafAkts,
    decimal? SinirAkts,
    YuzdeElliOnerisi? SinirOnerisi,
    string? KomisyonNotu,
    decimal? TamamlanmisMuafAkts,
    byte? TamamlanmisSinif,
    bool? SinifElleGirildi,
    byte? TamamlanmisYariyil,
    string? Bildirim,
    IReadOnlyList<string> Hatalar,
    bool Arsiv = false)
{
    public BasvuruOzeti? Ozet { get; init; }

    /// <summary>Yeni eşleştirme formunda seçili gelen dersler (öneriden seçilenler); kaydedilmiş değildir.</summary>
    public IReadOnlyList<int> SeciliKaynaklar { get; init; } = [];
    public IReadOnlyList<int> SeciliHedefler { get; init; } = [];

    // ---- Eşleştirme önerisi (AŞ9.3) ----
    public IReadOnlyList<int> OneriKaynaklari { get; init; } = [];
    public string? OneriIcerigi { get; init; }
    public string? OneriHatasi { get; init; }
    public EslestirmeOnerisi? Oneri { get; init; }

    /// <summary>Kaydedilmemiş not taslağı (varsa kayıtlı notla birlikte); boşsa kutuda kayıtlı not görünür.</summary>
    public string? NotTaslagi { get; init; }
}

/// <summary>Bir başvurunun salt okunur ayrıntısı. Telefon numarası bilerek yoktur.</summary>
public record BasvuruAyrintisiViewModel(
    int Id,
    string BasvuruNo,
    int? DonemId,
    string DonemAdi,
    string AdSoyad,
    string OgrenciNo,
    DateTime? GonderilmeZamani,
    string Durum,
    string DurumSinifi,
    string? GirisTuru,
    short? GirisYili,
    string? GeldigiUniversite,
    string? GeldigiFakulteProgram,
    string? KayitSekli,
    string? OgretimTuru,
    string TalepAciklamasi,
    string? TalepGerekcesi,
    IReadOnlyList<AyrintiDersi> Dersler,
    int TalepEdilenSayisi,
    IReadOnlyList<AyrintiBelgesi> Belgeler,
    BasvuruSuresi? Sure = null);
