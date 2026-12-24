namespace Intibak.Web.Domain;

/// <summary>
/// Dersin müfredattaki türü (Yönerge Md. 27: zorunlu, ortak zorunlu, seçmeli havuz).
/// Sayısal değerler veritabanında saklanır; değiştirilmez.
/// </summary>
public enum DersTuru : byte
{
    Zorunlu = 1,
    OrtakZorunlu = 2,
    Secmeli = 3
}
