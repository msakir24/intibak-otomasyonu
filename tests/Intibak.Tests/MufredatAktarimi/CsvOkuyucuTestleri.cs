using Intibak.Web.Services.MufredatAktarimi;

namespace Intibak.Tests.MufredatAktarimi;

public class CsvOkuyucuTestleri
{
    private static AktarimSayfasi Oku(string metin) => CsvOkuyucu.Oku("Dersler", new StringReader(metin));

    private static string?[] Hucreler(AktarimSatiri satir) => satir.Hucreler.Select(h => h.BosMu ? null : h.Metin).ToArray();

    [Fact]
    public void NoktaliVirgulAyracVeOndalikVirgul()
    {
        var sayfa = Oku("Ders kodu;Kredi;AKTS\n3301152;3,5;6\n");

        Assert.Equal(["Ders kodu", "Kredi", "AKTS"], sayfa.Basliklar);
        var satir = Assert.Single(sayfa.Satirlar);
        Assert.Equal(2, satir.ExcelSatirNo);
        Assert.Equal(["3301152", "3,5", "6"], Hucreler(satir));
    }

    [Fact]
    public void TirnakIcindeAyracSatirSonuVeTirnak()
    {
        var sayfa = Oku("Kod;Açıklama;Son\nA;\"bir; iki\nüç \"\"dört\"\"\";x\nB;;y");

        Assert.Equal(["A", "bir; iki\nüç \"dört\"", "x"], Hucreler(sayfa.Satirlar[0]));
        Assert.Equal(4, sayfa.Satirlar[1].ExcelSatirNo); // tırnak içindeki satır sonu satır numarasını ilerletir
        Assert.Equal(["B", null, "y"], Hucreler(sayfa.Satirlar[1])); // dosya sonunda satır sonu olmasa da okunur
    }

    [Fact]
    public void WindowsSatirSonuVeBosSatirlarSatirNumarasiniKorur()
    {
        var sayfa = Oku("Kod;Ad\r\nA;Bir\r\n\r\n;\r\nB;İki\r\n");

        Assert.Equal([2, 3, 4, 5], sayfa.Satirlar.Select(s => s.ExcelSatirNo));
        Assert.True(sayfa.Satirlar[1].BosMu);
        Assert.True(sayfa.Satirlar[2].BosMu);
        Assert.Equal(["B", "İki"], Hucreler(sayfa.Satirlar[3]));
    }

    [Fact]
    public void KapanmamisTirnakSatirNumarasiylaHataVerir()
    {
        var hata = Assert.Throws<FormatException>(() => Oku("Kod;Ad\nA;\"kapanmayan\n"));
        Assert.Contains("2. satırda", hata.Message);
    }

    [Fact]
    public void BosDosyaBosSayfadir()
    {
        var sayfa = Oku("");
        Assert.Empty(sayfa.Basliklar);
        Assert.Empty(sayfa.Satirlar);
    }

    [Fact]
    public void KlasordekiDosyalarSayfaOlarakOkunur_BomVeTurkceAd()
    {
        var klasor = Path.Combine(Path.GetTempPath(), "intibak-csv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(klasor);
        try
        {
            File.WriteAllText(Path.Combine(klasor, "Seçim Kuralları.csv"), "﻿Havuz kodu;Yarıyıl\nTEK-5;5\n", new System.Text.UTF8Encoding(false));
            File.WriteAllText(Path.Combine(klasor, "notlar.txt"), "okunmaz");

            var dosya = CsvOkuyucu.KlasorOku(klasor);

            var sayfa = Assert.Single(dosya.Sayfalar);
            Assert.Equal("Seçim Kuralları", sayfa.Ad);
            Assert.Equal("Havuz kodu", sayfa.Basliklar[0]); // BOM başlığa karışmaz
        }
        finally
        {
            Directory.Delete(klasor, recursive: true);
        }
    }
}
