namespace Intibak.Web.Domain;

/// <summary>
/// Bir dersin bir alanında esas kaynak ile başka bir kaynak arasında bulunan fark (ör. 3301776'nın AKTS'si PDF'te 4,
/// Bologna'da 6). Ders kaydında esas kaynağın (resmî müfredat PDF'i) değeri tutulur; karşı kaynağın değeri silinmez,
/// burada kayıt altına alınır. Farklar sessizce birleştirilmez; çözülmesi bölümün kararıdır.
/// </summary>
public class DersKaynakFarki
{
    public int Id { get; set; }

    public int DersId { get; set; }

    public Ders Ders { get; set; } = null!;

    public KaynakFarkiAlani Alan { get; set; }

    /// <summary>Esas kaynağın adı (ör. "Müfredat PDF'i, Senato 24.07.2026, 2026-37").</summary>
    public required string EsasKaynak { get; set; }

    /// <summary>Esas kaynaktaki değer, yazıldığı gibi; ders kaydındaki değer budur.</summary>
    public required string EsasDeger { get; set; }

    /// <summary>Karşılaştırılan kaynağın adı (ör. "Bologna").</summary>
    public required string KarsiKaynak { get; set; }

    /// <summary>Karşılaştırılan kaynaktaki değer, yazıldığı gibi.</summary>
    public required string KarsiDeger { get; set; }

    public string? Aciklama { get; set; }

    /// <summary>Farkın kaydedildiği an (UTC).</summary>
    public DateTime TespitZamani { get; set; }
}

/// <summary>Farkın bulunduğu alan. Sayısal saklanır; değerler değiştirilmez.</summary>
public enum KaynakFarkiAlani : byte
{
    Ad = 1,
    Kredi = 2,
    Akts = 3,
    Tur = 4,
    Yariyil = 5,
    TeorikSaat = 6,
    UygulamaSaat = 7,
    OgretimDili = 8,
}
