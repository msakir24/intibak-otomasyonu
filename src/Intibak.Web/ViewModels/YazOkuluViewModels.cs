using System.ComponentModel.DataAnnotations;
using Intibak.Web.Domain;
using Intibak.Web.Services.YazOkulu;

namespace Intibak.Web.ViewModels;

// ---- Öğrenci ve komisyon ekranlarında ortak ----

/// <param name="Uyusmazlik">Yalnızca görünüm için: uyuşmazlık satırı "kontrol edilemedi" satırından ayrılır.</param>
public sealed record YazKontrolSatiri(string Ad, string Sonuc, string Aciklama, bool Uyusmazlik);

/// <summary>Ön kontroller: sorunlar ayrı satırlarda, uygun görünenler tek satırda, notlar her durumda (Md. 18).</summary>
public sealed record YazKontrolGorunumu(IReadOnlyList<YazKontrolSatiri> Sorunlar, string? UygunOzeti, IReadOnlyList<string> Notlar)
{
    public static YazKontrolGorunumu Bos { get; } = new([], null, []);
}

public sealed record YazBelgeSatiri(int Id, BelgeTuru Tur, string TurAdi, string Ad, long Boyut, DateTime YuklenmeZamani, string Kontrol);

/// <summary>Bir ders kartının salt okunur görünümü.</summary>
public sealed class YazKartGorunumu
{
    public required int Id { get; init; }
    public required int BasvuruId { get; init; }
    public required string DersKodu { get; init; }
    public required string DersAdi { get; init; }
    public required string DersKredisi { get; init; }
    public required string DersAktsi { get; init; }
    public required string DersDili { get; init; }
    public byte? DersYariyili { get; init; }
    public required string DersDurumu { get; init; }
    public string? MevcutNot { get; init; }

    public required string KarsiUniversite { get; init; }
    public required string KarsiProgram { get; init; }

    /// <summary>Program ÖSYM listesinden seçilmedi, elle yazıldı (Y17.10).</summary>
    public required bool OgrenciBeyani { get; init; }
    public string? TabanPuan { get; init; }
    public required string KarsiDersKodu { get; init; }
    public required string KarsiDersAdi { get; init; }
    public required string YerelKredi { get; init; }
    public string? KarsiAkts { get; init; }
    public required string KarsiDil { get; init; }
    public required string Tarihler { get; init; }

    /// <summary>Yalnızca geçerli http/https adresleri; değilse null (bağlantı olarak gösterilmez).</summary>
    public string? TakvimBaglantisi { get; init; }
    public string? IcerikBaglantisi { get; init; }
    public int? IcerikBelgeId { get; init; }
    public string? IcerikBelgeAdi { get; init; }

    public required YazKontrolGorunumu Kontroller { get; init; }

    /// <summary>Öğrenci ekranında yalnızca sonuçlar yayınlandıktan sonra doludur (Y20.2).</summary>
    public YazOkuluGorusu? Gorus { get; init; }
    public string? Gerekce { get; init; }
    public bool IcerikDegerlendirildi { get; init; }

    /// <summary>"Uygun değil" için önerilen gerekçe (Y19.2); yalnızca komisyon ekranında.</summary>
    public string? GerekceOnerisi { get; init; }
}

// ---- Öğrenci ----

public sealed record YazBasvuruSatiri(int Id, string BasvuruNo, short Yil, string Durum, bool Taslak, int DersSayisi, DateTime GuncellenmeZamani);

public sealed class YazOkuluAnaViewModel
{
    /// <summary>Açık başvuru döneminin yılı; açık dönem yoksa null.</summary>
    public short? AcikDonemYili { get; init; }
    public required bool DonemdeBasvuruVar { get; init; }
    public required bool ProfilDolu { get; init; }
    public required IReadOnlyList<YazBasvuruSatiri> Basvurular { get; init; }
}

/// <summary>Bir tür belgenin yükleme alanı ve listesi; 1. adımda transkript, 2. adımda ders içerikleri.</summary>
/// <param name="SaltOkunur">Dönem kapalı veya sonuçlar yayınlanmış: belgeler indirilebilir, eklenip silinemez.</param>
public sealed record YazBelgeAlani(int BasvuruId, BelgeTuru Tur, string Etiket, string BosMetni, IReadOnlyList<YazBelgeSatiri> Belgeler, bool YeniEklenebilir,
    bool SaltOkunur);

/// <summary>1. adım. GANO ve taban puan burada yoktur: öğrenci giremez (Md. 17). Krediler metin alınır; virgül ve nokta kabul edilir.</summary>
public sealed class YazGenelFormu
{
    [Display(Name = "Staj durumu")]
    public StajDurumu? StajDurumu { get; set; }

    [Display(Name = "Staj başlangıcı")]
    public DateOnly? StajBaslangic { get; set; }

    [Display(Name = "Staj bitişi")]
    public DateOnly? StajBitis { get; set; }

    [Display(Name = "Mezuniyet beyanı")]
    public bool MezuniyetBeyani { get; set; }

    [Display(Name = "Kredi")]
    public string? OncekiKredi { get; set; }

    [Display(Name = "AKTS")]
    public string? OncekiAkts { get; set; }

    [Display(Name = "Kredi")]
    public string? SuKredi { get; set; }

    [Display(Name = "AKTS")]
    public string? SuAkts { get; set; }
}

public sealed class YazGenelViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public required short Yil { get; init; }
    public required string GirisTuru { get; init; }
    public required string OgretimTuru { get; init; }
    public required string YerlestigiYil { get; init; }

    /// <summary>Programın taban puanı; ÖSYM tablosu veya program kodu yoksa null.</summary>
    public string? TabanPuan { get; init; }

    /// <summary>Puan karşılaştırmasının esası bölümce doğrulanmalı (Y18.5).</summary>
    public required bool EsasDogrulanmali { get; init; }
    public required (int Normal, int Mezuniyet) DersSiniri { get; init; }
    public required YazBelgeAlani Transkript { get; init; }
    public required YazGenelFormu Form { get; init; }

    /// <summary>Doluysa sayfa salt okunurdur ve bu açıklama gösterilir.</summary>
    public string? DonemEngeli { get; init; }
}

public sealed class YazDerslerViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public required IReadOnlyList<YazKartGorunumu> Kartlar { get; init; }
    public required YazKontrolGorunumu GenelKontroller { get; init; }
    public required int DersSiniri { get; init; }
    public required bool KartEklenebilir { get; init; }
    public required YazBelgeAlani Icerikler { get; init; }

    /// <summary>Doluysa sayfa salt okunurdur ve bu açıklama gösterilir.</summary>
    public string? DonemEngeli { get; init; }
}

/// <summary>2. adımda bir ders kartının formu. Taban puan alanı bilerek yoktur (Y17.9, Y17.10).</summary>
public sealed class YazKartFormu
{
    [Display(Name = "Bölüm dersi")]
    public int? DersId { get; set; }

    [Display(Name = "Ders durumu")]
    public YazOkuluDersDurumu? DersDurumu { get; set; }

    [Display(Name = "Mevcut not")]
    public HarfNotu? MevcutNot { get; set; }

    [Display(Name = "Üniversite veya program ara")]
    [StringLength(100, ErrorMessage = "Arama metni en fazla {1} karakter olabilir.")]
    public string? Arama { get; set; }

    /// <summary>ÖSYM listesinden seçilen program; boşsa elle yazılan adlar kullanılır.</summary>
    public int? ProgramId { get; set; }

    [Display(Name = "Üniversite")]
    public string? KarsiUniversite { get; set; }

    [Display(Name = "Program")]
    public string? KarsiProgram { get; set; }

    [Display(Name = "Dersin kodu")]
    public string? KarsiDersKodu { get; set; }

    [Display(Name = "Dersin adı")]
    public string? KarsiDersAdi { get; set; }

    [Display(Name = "Yerel kredi")]
    public string? YerelKredi { get; set; }

    [Display(Name = "AKTS")]
    public string? KarsiAkts { get; set; }

    [Display(Name = "Öğretim dili")]
    public int? KarsiOgretimDiliId { get; set; }

    [Display(Name = "Yaz okulu başlangıcı")]
    public DateOnly? YazOkuluBaslangic { get; set; }

    [Display(Name = "Yaz okulu bitişi")]
    public DateOnly? YazOkuluBitis { get; set; }

    [Display(Name = "Akademik takvim bağlantısı")]
    public string? TakvimBaglantisi { get; set; }

    [Display(Name = "Ders içeriği bağlantısı")]
    public string? IcerikBaglantisi { get; set; }

    [Display(Name = "Ders içeriği belgesi")]
    public int? IcerikBelgeId { get; set; }
}

public sealed record YazProgramSecenegi(int Id, string Universite, string Program, string Ayrinti);

public sealed class YazKartViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public int? KartId { get; init; }
    public required YazKartFormu Form { get; init; }
    public required IReadOnlyList<YazDersSecenegi> Dersler { get; init; }
    public required IReadOnlyDictionary<int, string> Diller { get; init; }
    public required IReadOnlyList<(int Id, string Ad)> IcerikBelgeleri { get; init; }

    /// <summary>Seçili program ve arama sonuçları.</summary>
    public required IReadOnlyList<YazProgramSecenegi> Programlar { get; init; }

    /// <summary>Program aramasının sonucu veya neden aranamadığı; arama yapılmadıysa null.</summary>
    public string? AramaIletisi { get; init; }
}

public sealed class YazGonderViewModel
{
    public required BasvuruYanModeli Yan { get; init; }
    public required IReadOnlyList<(string Ad, string Deger)> Genel { get; init; }
    public required IReadOnlyList<YazKartGorunumu> Kartlar { get; init; }
    public required YazKontrolGorunumu GenelKontroller { get; init; }
    public required IReadOnlyList<string> Belgeler { get; init; }
    public required IReadOnlyList<string> Eksikler { get; init; }

    /// <summary>Doluysa sayfa salt okunurdur ve bu açıklama gösterilir.</summary>
    public string? DonemEngeli { get; init; }
}

/// <summary>Gönderilmiş başvuru; görüşler yalnızca yayından sonra doludur.</summary>
public sealed class YazSonucViewModel
{
    public required int Id { get; init; }
    public required string BasvuruNo { get; init; }
    public required short Yil { get; init; }
    public required string Durum { get; init; }
    public required bool SonucVar { get; init; }
    public DateTime? GonderilmeZamani { get; init; }
    public required IReadOnlyList<(string Ad, string Deger)> Genel { get; init; }
    public required IReadOnlyList<YazKartGorunumu> Kartlar { get; init; }
    public required YazKontrolGorunumu GenelKontroller { get; init; }
    public required IReadOnlyList<YazBelgeSatiri> Belgeler { get; init; }
}

// ---- Komisyon ----

public sealed class YazPanelDonemSatiri
{
    public required YazOkuluDonemOzeti Ozet { get; init; }
    public required string Durum { get; init; }
    public required IReadOnlyList<string> YayinEngelleri { get; init; }
    public bool Yayinlandi => Ozet.SonucYayinlanmaZamani is not null;
}

public sealed class YazPanelDonemlerViewModel
{
    public required IReadOnlyList<YazPanelDonemSatiri> Donemler { get; init; }

    /// <summary>Açılabilecek yıllar; açık dönem varsa boş (aynı anda tek dönem açık olabilir).</summary>
    public required IReadOnlyList<short> AcilabilirYillar { get; init; }

    /// <summary>Dönem açma, kapatma ve yayın yalnızca komisyon başkanındadır (Karar Y-8).</summary>
    public required bool DonemYonetebilir { get; init; }
}

public sealed class YazPanelListeViewModel
{
    public required int DonemId { get; init; }
    public required short Yil { get; init; }
    public required bool Yayinlandi { get; init; }
    public required IReadOnlyList<YazOkuluListeSatiri> Satirlar { get; init; }
}

public sealed class YazGorusSatirFormu
{
    public int KartId { get; set; }
    public YazOkuluGorusu? Gorus { get; set; }
    public string? Gerekce { get; set; }
    public bool IcerikDegerlendirildi { get; set; }
}

public sealed class YazGorusFormu
{
    public string? SurumDamgasi { get; set; }
    public List<YazGorusSatirFormu> Kartlar { get; set; } = [];

    /// <summary>Kaydettikten sonra değerlendirmeyi de tamamla.</summary>
    public bool Tamamla { get; set; }
}

public sealed class YazPanelAyrintiViewModel
{
    public required int Id { get; init; }
    public required int DonemId { get; init; }
    public required short Yil { get; init; }
    public required string BasvuruNo { get; init; }
    public required string OgrenciNo { get; init; }
    public required string AdSoyad { get; init; }
    public required string Durum { get; init; }
    public required string DurumSinifi { get; init; }
    public DateTime? GonderilmeZamani { get; init; }
    public required IReadOnlyList<(string Ad, string Deger)> Genel { get; init; }
    public required IReadOnlyList<YazKartGorunumu> Kartlar { get; init; }
    public required YazKontrolGorunumu GenelKontroller { get; init; }
    public required IReadOnlyList<YazBelgeSatiri> Belgeler { get; init; }

    /// <summary>Kaydın güncel sürümü; yeniden açma için. Görüş formu kendi sürümünü taşır.</summary>
    public required string SurumDamgasi { get; init; }

    /// <summary>Kullanıcı görüş girebilir: komisyon rolü, tamamlanmamış ve yayınlanmamış başvuru.</summary>
    public required bool Duzenlenebilir { get; init; }
    public required bool YenidenAcilabilir { get; init; }

    /// <summary>Görüşler neden değiştirilemiyor (yayınlandı veya tamamlandı); değiştirilebiliyorsa null.</summary>
    public string? DuzenlemeEngeli { get; init; }
    public IReadOnlyList<string> Hatalar { get; init; } = [];

    /// <summary>Görüş alanlarının değerleri: kayıtlı görüşler veya kaydedilemeyen girdi. Satırlar <see cref="Kartlar"/> ile aynı sıradadır.</summary>
    public required YazGorusFormu Form { get; init; }
}

public sealed class YazTabanPuanFormu
{
    [Display(Name = "Yıl")]
    public short? Yil { get; set; }

    [Display(Name = "Sınav")]
    public OsymSinavi? Sinav { get; set; }
}

public sealed class YazTabanPuanViewModel
{
    public required IReadOnlyList<OsymTabloOzeti> Tablolar { get; init; }
    public required YazTabanPuanFormu Form { get; init; }

    /// <summary>Yüklenmeyen dosyanın hataları ve uyarıları.</summary>
    public IReadOnlyList<string> Bildirimler { get; init; } = [];
    public int GosterilmeyenBildirim { get; init; }
    public required bool Yukleyebilir { get; init; }

    /// <summary>Bölümün ÖSYM program kodu tanımlı olmayan sınavlar; onlarda taban puan karşılaştırılamaz (Karar Y-2).</summary>
    public required IReadOnlyList<string> KoduEksikSinavlar { get; init; }
}

public sealed class YazDersDurumuSatirFormu
{
    public int DersId { get; set; }
    public YazOkuluDurumu? Durum { get; set; }

    /// <summary>Sayfa açıldığındaki durum; yalnızca değiştirilen satırlar yazılır, başkasının bu arada yaptığı değişiklik ezilmez.</summary>
    public YazOkuluDurumu? Onceki { get; set; }
}

public sealed class YazDersDurumuFormu
{
    public int MufredatId { get; set; }
    public short Yil { get; set; }
    public List<YazDersDurumuSatirFormu> Satirlar { get; set; } = [];
}

public sealed class YazDersDurumlariViewModel
{
    public GecerliMufredat? Mufredat { get; init; }
    public required short Yil { get; init; }
    public required IReadOnlyList<short> Yillar { get; init; }
    public required IReadOnlyList<DersYazDurumuSatiri> Satirlar { get; init; }
    public string? Engel { get; init; }
    public required bool Duzenleyebilir { get; init; }
}
