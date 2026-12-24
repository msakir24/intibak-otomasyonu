using System.Text;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Müfredat şablonunun CSV biçimi: her sayfa ayrı bir dosyadır, sayfa adı dosya adıdır (ör. "Dersler.csv"). Ayraç
/// noktalı virgüldür (Türkçe Excel'in CSV biçimi; "3,5" gibi ondalıklar tırnak gerektirmez). Alan çift tırnak içinde
/// ayraç, satır sonu ve "" (tırnak) içerebilir. İlk satır başlıktır; satır numarası dosyadaki satır numarasıdır, böylece
/// hata raporları dosyayı açan kişinin gördüğü satırı gösterir. Hücreler metin olarak okunur; sayı ve liste değerlerini
/// doğrulama (HucreAyristirici) yorumlar. Paket gerektirmez.
/// </summary>
public static class CsvOkuyucu
{
    public const char Ayrac = ';';
    public const string Uzanti = ".csv";

    /// <summary>Klasördeki bütün .csv dosyalarını, ad sırasıyla, birer sayfa olarak okur. Dosyalar UTF-8 olmalıdır (BOM'lu ya da BOM'suz).</summary>
    public static AktarimDosyasi KlasorOku(string klasor)
    {
        var dosyalar = Directory.GetFiles(klasor, "*" + Uzanti).Order(StringComparer.Ordinal).ToList();
        if (dosyalar.Count == 0) throw new FileNotFoundException($"'{klasor}' klasöründe CSV dosyası yok.");

        return new AktarimDosyasi(dosyalar
            .Select(yol =>
            {
                using var okuyucu = new StreamReader(yol, new UTF8Encoding(false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true);
                return Oku(Path.GetFileNameWithoutExtension(yol), okuyucu);
            })
            .ToList());
    }

    /// <summary>Bir CSV metnini sayfa olarak okur. Kapanmamış tırnak <see cref="FormatException"/> fırlatır (satır numarasıyla).</summary>
    public static AktarimSayfasi Oku(string sayfaAdi, TextReader okuyucu)
    {
        var kayitlar = Kayitlar(sayfaAdi, okuyucu.ReadToEnd()).ToList();
        if (kayitlar.Count == 0) return new AktarimSayfasi(sayfaAdi, [], []);

        var basliklar = kayitlar[0].Alanlar;
        var satirlar = kayitlar.Skip(1)
            .Select(k => new AktarimSatiri(k.SatirNo, k.Alanlar.Select(Hucre).ToList()))
            .ToList();
        return new AktarimSayfasi(sayfaAdi, basliklar, satirlar, kayitlar[0].SatirNo);
    }

    private static HucreDegeri Hucre(string metin) =>
        string.IsNullOrWhiteSpace(metin) ? HucreDegeri.Bos : HucreDegeri.MetinOlarak(metin);

    private sealed record Kayit(int SatirNo, IReadOnlyList<string> Alanlar);

    private static IEnumerable<Kayit> Kayitlar(string sayfaAdi, string metin)
    {
        var alanlar = new List<string>();
        var alan = new StringBuilder();
        var satir = 1;
        var kayitBaslangici = 1;
        var tirnakta = false;
        var i = 0;

        while (i < metin.Length)
        {
            var c = metin[i];
            if (tirnakta)
            {
                if (c == '"' && i + 1 < metin.Length && metin[i + 1] == '"') { alan.Append('"'); i += 2; continue; }
                if (c == '"') { tirnakta = false; i++; continue; }
                if (c == '\n') satir++;
                if (c != '\r') alan.Append(c);
                i++;
                continue;
            }

            switch (c)
            {
                case '"' when alan.Length == 0:
                    tirnakta = true;
                    break;
                case Ayrac:
                    alanlar.Add(alan.ToString());
                    alan.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    alanlar.Add(alan.ToString());
                    alan.Clear();
                    yield return new Kayit(kayitBaslangici, alanlar);
                    alanlar = [];
                    satir++;
                    kayitBaslangici = satir;
                    break;
                default:
                    alan.Append(c);
                    break;
            }
            i++;
        }

        if (tirnakta) throw new FormatException($"'{sayfaAdi}' dosyasında {kayitBaslangici}. satırda başlayan tırnak kapanmamış.");
        // Dosya satır sonu olmadan bitebilir; son kayıt yine okunur. Dosya sonundaki boş satır kayıt sayılmaz.
        if (alan.Length > 0 || alanlar.Count > 0)
        {
            alanlar.Add(alan.ToString());
            yield return new Kayit(kayitBaslangici, alanlar);
        }
    }
}
