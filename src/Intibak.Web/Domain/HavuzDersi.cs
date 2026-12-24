namespace Intibak.Web.Domain;

/// <summary>
/// Seçmeli havuz ile ders arasındaki çoktan çoğa bağlantı. Anahtar (SecmeliHavuzId, DersId) çiftidir.
/// Model bir dersin birden çok havuzda olmasına izin verir; bunun bir iş kuralı olduğu varsayılmaz.
/// </summary>
public class HavuzDersi
{
    public int SecmeliHavuzId { get; set; }

    public SecmeliHavuz SecmeliHavuz { get; set; } = null!;

    public int DersId { get; set; }

    public Ders Ders { get; set; } = null!;
}
