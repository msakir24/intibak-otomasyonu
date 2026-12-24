namespace Intibak.Web.Domain;

/// <summary>Bir öğrenciye ait kayıt (başvuru, belge). Sahibi, öğrencinin kullanıcı kimliğiyle belirlenir.</summary>
public interface IOgrenciKaydi
{
    string OgrenciKullaniciId { get; }

    /// <summary>Kayıt gönderilmiş bir başvuruya mı ait? Taslak yalnızca öğrencinindir; personel göremez (B6 kararı 1).</summary>
    bool GonderildiMi { get; }
}
