namespace Intibak.Web.Domain;

/// <summary>
/// Bir yılın ve sınavın ÖSYM taban puan tablosu (Yönerge Md. 26). Aynı yıl ve sınav için yeni tablo yüklenince önceki
/// silinmez, etkinliği kalkar: başvurulardaki kaynak bilgisi korunur (Karar Y-3, geçici). Etkin olmayan tablo hiçbir
/// karşılaştırmada kullanılmaz.
/// </summary>
public class OsymTabanPuanTablosu
{
    public int Id { get; set; }

    public short Yil { get; set; }

    public OsymSinavi Sinav { get; set; }

    public required string DosyaAdi { get; set; }

    public required string Sha256 { get; set; }

    public DateTime YuklenmeZamani { get; set; }

    public required string YukleyenKullaniciId { get; set; }

    /// <summary>İçe aktarılan program satırı sayısı.</summary>
    public int ProgramSayisi { get; set; }

    public bool Etkin { get; set; }

    public ICollection<OsymProgramPuani> Programlar { get; set; } = new List<OsymProgramPuani>();
}

/// <summary>
/// Tablodaki bir program satırı. Alanlar projenin kendi CSV şablonuna göredir; gerçek ÖSYM dosyası henüz görülmedi,
/// gelince yeniden değerlendirilir.
/// </summary>
public class OsymProgramPuani
{
    public int Id { get; set; }

    public int TabloId { get; set; }

    public OsymTabanPuanTablosu Tablo { get; set; } = null!;

    public required string ProgramKodu { get; set; }

    public required string UniversiteAdi { get; set; }

    public OsymUniversiteTuru UniversiteTuru { get; set; }

    /// <summary>Fakülte veya yüksekokul adı.</summary>
    public string? BirimAdi { get; set; }

    public required string ProgramAdi { get; set; }

    public OsymPuanTuru PuanTuru { get; set; }

    public OsymOgretimTuru OgretimTuru { get; set; }

    /// <summary>Yalnızca vakıf üniversitesinde doludur.</summary>
    public OsymBursDurumu? BursDurumu { get; set; }

    /// <summary>En küçük (taban) puan; programa yerleşen yoksa boştur.</summary>
    public decimal? EnKucukPuan { get; set; }
}

/// <summary>Puanın ait olduğu sınav. ÖSYM, YKS ve DGS tablolarını ayrı yayımlar. Değerler değiştirilmez.</summary>
public enum OsymSinavi : byte
{
    Yks = 1,
    Dgs = 2,
}

public enum OsymPuanTuru : byte
{
    Say = 1,
    Ea = 2,
    Soz = 3,
    Dil = 4,
    Tyt = 5,
}

public enum OsymUniversiteTuru : byte
{
    Devlet = 1,
    Vakif = 2,

    /// <summary>Devlet veya vakıf ayrımına girmeyenler (ör. yurt dışı).</summary>
    Diger = 3,
}

public enum OsymOgretimTuru : byte
{
    Normal = 1,
    IkinciOgretim = 2,
    Diger = 3,
}

public enum OsymBursDurumu : byte
{
    Burssuz = 1,
    KismiBurslu = 2,
    Burslu = 3,
}
