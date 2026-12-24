using System.Globalization;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Veritabanındaki Turkish_CI_AS harmanlamasıyla uyumlu metin karşılaştırması: Türkçe kurallarla büyük/küçük harfe duyarsız
/// (İ = i, I = ı), aksana duyarlı (c ≠ ç), genişliğe ve kana türüne duyarsız. ToUpper/ToLower ile eşleştirme yapılmaz.
/// Uç durumlarda (ör. görünmez karakterler) .NET ile SQL Server farklı davranabilir; son güvence veritabanındaki benzersiz
/// indeks ve içe aktarmanın tek transaction'ıdır.
/// </summary>
public static class TurkceKarsilastirma
{
    private const CompareOptions Secenekler =
        CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Sözlük ve küme anahtarları için (ör. dosyada tekrar eden ders kodu).</summary>
    public static StringComparer Karsilastirici { get; } = StringComparer.Create(Turkce, Secenekler);

    public static bool Esit(string? a, string? b) => Karsilastirici.Equals(a, b);

    /// <summary>Baştaki ve sondaki boşluğu kırpar; aradaki boşluklara dokunmaz (BİL 101 ≠ BİL101).</summary>
    public static string Kirp(string? metin) => metin?.Trim() ?? string.Empty;

    /// <summary>Sayfa, sütun ve alan adlarının eşleştirilmesi: kırpılmış hâlleri Türkçe kurallarla karşılaştırılır.</summary>
    public static bool AdEsit(string? a, string? b) => Esit(Kirp(a), Kirp(b));
}
