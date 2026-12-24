namespace Intibak.Web.Domain;

/// <summary>
/// Komisyonun bir eşleştirme için verdiği muafiyet kararı (Yönerge Md. 14). Transkriptte notu bulunmadan başarılı/geçti
/// olarak belirtilen derslerin muafiyetinde (M) harf notu girilir ve ortalamaya dâhil edilmez (SÜ-Y Md. 8/8). Komisyonun
/// ara kararıdır, Fakülte Yönetim Kurulu kararı değildir; öğrenciye gösterilmez (Md. 16). Sayısal saklanır; değerler
/// değiştirilmez. Görünen adlar <c>IntibakKurallari.KararAdi</c>'dan alınır.
/// </summary>
public enum MuafiyetKarari : byte
{
    AA = 1,
    BA = 2,
    BB = 3,
    CB = 4,
    CC = 5,
    /// <summary>(M) harf notu: notsuz başarılı dersin muafiyeti; ortalamaya dâhil edilmez (SÜ-Y Md. 8/8).</summary>
    M = 6,
    MuafDegil = 7,
}
