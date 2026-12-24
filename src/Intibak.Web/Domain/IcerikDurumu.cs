namespace Intibak.Web.Domain;

/// <summary>
/// Ders içeriğinin durumu. Sayısal saklanır; değerler değiştirilmez. İçeriği olmayan ders boş metinle değil, açık bir
/// durumla temsil edilir; böylece "henüz bakılmadı" ile "kaynakta yok" birbirinden ayrılır.
/// </summary>
public enum IcerikDurumu : byte
{
    /// <summary>Kaynak henüz kontrol edilmedi.</summary>
    Alinmadi = 1,

    /// <summary>İçerik kaynakta tam olarak var ve alındı.</summary>
    Mevcut = 2,

    /// <summary>İçerik kaynakta var ama eksik (ör. bazı haftaları boş); alınan kısım saklanır.</summary>
    Eksik = 3,

    /// <summary>Kaynak kontrol edildi, içerik yok. İçerik uydurulmaz; bölümden istenir.</summary>
    Yok = 4,
}
