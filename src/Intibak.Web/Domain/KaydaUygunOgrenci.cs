namespace Intibak.Web.Domain;

/// <summary>Kurum listesindeki kayıt uygunluğu. Kullanıcı hesabı ve başvuru bu listeden bağımsızdır.</summary>
public sealed class KaydaUygunOgrenci
{
    public required string OgrenciNo { get; init; }
    public required string AdSoyad { get; set; }
    public required string Eposta { get; set; }
}
