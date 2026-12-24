namespace Intibak.Web.Domain;

/// <summary>
/// Yaz okulu başvuru numaralarının yıl bazındaki sayacı. Muafiyetin <see cref="BasvuruNoSayaci"/> sayacından ayrıdır
/// (Karar Y-9, geçici); silinen taslağın numarası yeniden verilmez.
/// </summary>
public class YazOkuluNoSayaci
{
    public short Yil { get; set; }

    public int SonSira { get; set; }
}
