using Intibak.Web.Domain;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>Sabit listeli bir sütunun kabul edilen yazımı ve karşılık gelen değer.</summary>
public sealed record ListeSecenegi<T>(string Ad, T Deger);

/// <summary>
/// Şablondaki sabit listeler (proje notları §10). Yalnızca bu yazımlar kabul edilir; eşleştirme Türkçe kurallarla
/// büyük/küçük harfe duyarsızdır. Öğretim dili ve havuz türü listeleri veritabanından gelir; burada yer almaz.
/// </summary>
public static class ListeSecenekleri
{
    public static IReadOnlyList<ListeSecenegi<DersTuru>> DersTurleri { get; } =
    [
        new("Zorunlu", DersTuru.Zorunlu),
        new("Ortak zorunlu", DersTuru.OrtakZorunlu),
        new("Seçmeli", DersTuru.Secmeli),
    ];

    /// <summary>Boş hücre "Belirtilmedi" demektir ve kayıt oluşturmaz; bu yüzden listede yoktur.</summary>
    public static IReadOnlyList<ListeSecenegi<YazOkuluDurumu>> YazOkuluDurumlari { get; } =
    [
        new("Açılıyor", YazOkuluDurumu.Aciliyor),
        new("Açılmıyor", YazOkuluDurumu.Acilmiyor),
    ];

    /// <summary>"Kaynak Farkları" sayfasındaki alan adları.</summary>
    public static IReadOnlyList<ListeSecenegi<KaynakFarkiAlani>> KaynakFarkiAlanlari { get; } =
    [
        new("Ad", KaynakFarkiAlani.Ad),
        new("Kredi", KaynakFarkiAlani.Kredi),
        new("AKTS", KaynakFarkiAlani.Akts),
        new("Ders türü", KaynakFarkiAlani.Tur),
        new("Yarıyıl", KaynakFarkiAlani.Yariyil),
        new("Teorik saat", KaynakFarkiAlani.TeorikSaat),
        new("Uygulama saat", KaynakFarkiAlani.UygulamaSaat),
        new("Öğretim dili", KaynakFarkiAlani.OgretimDili),
    ];
}
