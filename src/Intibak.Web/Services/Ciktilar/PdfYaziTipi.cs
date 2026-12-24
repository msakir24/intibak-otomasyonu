using PdfSharp.Fonts;

namespace Intibak.Web.Services.Ciktilar;

internal static class PdfYaziTipi
{
    // PDFsharp/MigraDoc 6.2.4 aynı anda birden çok belge çizerken sözcükleri seyrek olarak yanlış konuma yazıyor
    // (süreç genelinde paylaşılan durum). Bütün ölçüm ve çizimler bu kilitle sıraya alınır.
    internal static readonly Lock CizimKilidi = new();

    static PdfYaziTipi()
    {
        if (OperatingSystem.IsWindows()) GlobalFontSettings.UseWindowsFontsUnderWindows = true;
    }

    public static void Hazirla() { }
}
