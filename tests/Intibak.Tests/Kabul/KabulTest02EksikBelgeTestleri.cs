using System.Text;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;

namespace Intibak.Tests.Kabul;

/// <summary>
/// Yönerge Md. 33 kabul testi 2: "Yanlış türde veya eksik belgeyle başvuru gönderilemez; personel de eksik belgeli başvuru
/// oluşturamaz." Bu dosya öğrenci yolunun kural düzeyindeki senaryosunu sınar (SQL'siz). SINIRLAR: (a) "yanlış tür"
/// bugün yalnızca dosya düzeyinde (uzantı, boyut, PDF imzası) ve belge türü/ders bağı düzeyinde denetlenir; belge
/// içeriğinin gerçekten transkript olup olmadığı otomatik doğrulanmaz (AŞ9, yapay zekâ kapalı). (b) Personelin öğrenci adına
/// başvuru yolu veritabanı gerektirir (`SqlServerOgrenciAdinaBasvuruTestleri`, bu ortamda atlanır). Veriler sentetiktir.
/// </summary>
public class KabulTest02EksikBelgeTestleri
{
    private static readonly byte[] Pdf = "%PDF-1.7\n"u8.ToArray();

    private static readonly KontrolBelgesi Transkript = new(1, BelgeTuru.Transkript, BelgeKontrolDurumu.KontrolEdilmedi, "transkript.pdf");
    private static readonly KontrolBelgesi Icerik = new(2, BelgeTuru.DersIcerigi, BelgeKontrolDurumu.KontrolEdilmedi, "icerik.pdf");

    private static KontrolDersi Ders(int id, int? icerikBelgeId) =>
        new(id, $"TST{id}", HarfNotu.BB, false, icerikBelgeId, false, 6, null);

    private static GonderimGirdisi Girdi(IReadOnlyList<KontrolBelgesi> belgeler, IReadOnlyList<KontrolDersi> dersler) =>
        new(true, true, MuafiyetTalebiTuru.TumUygunDersler, null, belgeler, dersler, true);

    [Fact]
    public void Kabul02_EksiksizBasvuruGonderilebilir()
    {
        Assert.Empty(GonderimKontrolu.Eksikler(Girdi([Transkript, Icerik], [Ders(1, 2)])));
    }

    [Fact]
    public void Kabul02_TranskriptiOlmayanBasvuruGonderilemez()
    {
        // Yalnızca ders içeriği yüklenmiş: başka türde belge transkript yerine geçmez.
        var eksikler = GonderimKontrolu.Eksikler(Girdi([Icerik], [Ders(1, 2)]));

        Assert.Contains("2. adım: transkript yüklenmemiş.", eksikler);
    }

    [Fact]
    public void Kabul02_YanlisTurdekiBelgeDersIcerigiYerineGecmez()
    {
        // Ders içeriği olarak transkript belgesi (Id 1) seçilmiş: içerik belgesi sayılmaz.
        var eksikler = GonderimKontrolu.Eksikler(Girdi([Transkript], [Ders(1, 1)]));

        Assert.Equal(["TST1: içerik belgesi seçilmemiş."], eksikler);
    }

    [Fact]
    public void Kabul02_KontroldenGecmeyenBelgeIleBasvuruGonderilemez()
    {
        var gecmeyen = Icerik with { Kontrol = BelgeKontrolDurumu.Gecmedi };

        var eksikler = GonderimKontrolu.Eksikler(Girdi([Transkript, gecmeyen], [Ders(1, 2)]));

        Assert.Contains(eksikler, e => e.Contains("“icerik.pdf” belgesi kontrolden geçmedi"));
    }

    [Theory]
    [InlineData("transkript.pdf", "MZ\x90\0\x03")]  // çalıştırılabilir dosya, uzantısı pdf
    [InlineData("transkript.pdf", "<html")]
    [InlineData("transkript.docx", "%PDF-")]        // doğru imza, yanlış uzantı
    public void Kabul02_YanlisTurdekiDosyaYuklenemez(string ad, string bas)
    {
        Assert.NotNull(BelgeKurallari.DosyaHatasi(ad, 100, Encoding.Latin1.GetBytes(bas)));
    }

    [Fact]
    public void Kabul02_GecerliPdfYuklenebilir()
    {
        Assert.Null(BelgeKurallari.DosyaHatasi("transkript.pdf", 1234, Pdf));
    }
}
