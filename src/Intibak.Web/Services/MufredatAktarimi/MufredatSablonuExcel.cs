using ClosedXML.Excel;
using S = Intibak.Web.Services.MufredatAktarimi.MufredatSablonu;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Boş müfredat şablonu (.xlsx). Sayfa ve sütun adları <see cref="MufredatSablonu"/>'ndan gelir; örnek ders yazılmaz.
/// Liste değerli sütunların açılır listeleri, "Açıklama" sayfasındaki değer sütunlarına bağlıdır (içe aktarma bu sayfayı
/// okumaz); öğretim dili ve havuz türü veritabanındaki kayıtlardır.
/// </summary>
public static class MufredatSablonuExcel
{
    public const string DosyaAdi = "mufredat-sablonu.xlsx";

    private static readonly HashSet<string> MetinSutunlari = [S.DersKodu, S.DersAdi, S.HavuzKodu, S.HavuzAdi];

    // Sayfa, sütun, zorunluluk, kural. Yalnızca içe aktarmanın gerçekten denetlediği kurallar yazılır.
    private static readonly string[][] Kurallar =
    [
        [S.MufredatSayfasi, S.MufredatAdiAlani, "Zorunlu", $"En fazla {SatirDogrulayici.MufredatAdiEnUzun} karakter. Sistemde aynı adla müfredat varsa dosya kaydedilmez."],
        [S.MufredatSayfasi, S.YazOkuluYiliAlani, "Koşullu", "Yaz döneminin yapıldığı takvim yılı (2025–2026 öğretim yılının yaz dönemi: 2026). Dersler sayfasında yaz okulu durumu girildiyse zorunlu."],
        [S.Dersler.Ad, S.DersKodu, "Zorunlu", $"En fazla {SatirDogrulayici.DersKoduEnUzun} karakter; sayfada tekrar edemez."],
        [S.Dersler.Ad, S.DersAdi, "Zorunlu", $"En fazla {SatirDogrulayici.DersAdiEnUzun} karakter."],
        [S.Dersler.Ad, S.Yariyil, "Koşullu", $"{MufredatKurallari.EnAzYariyil}–{MufredatKurallari.EnFazlaYariyil} arası tam sayı. Yalnızca seçmeli derste boş olabilir."],
        [S.Dersler.Ad, S.Kredi, "Zorunlu", "0–999,99 arası; en fazla 2 ondalık basamak. Yuvarlama yapılmaz."],
        [S.Dersler.Ad, S.Akts, "Zorunlu", "0–999,99 arası; en fazla 2 ondalık basamak. Yuvarlama yapılmaz."],
        [S.Dersler.Ad, S.OgretimDili, "Zorunlu", "Listeden seçilir."],
        [S.Dersler.Ad, S.DersTuru, "Zorunlu", "Listeden seçilir. Seçmeli ders en az bir havuza bağlanmalıdır."],
        [S.Dersler.Ad, S.YazOkulu, "İsteğe bağlı", "Listeden seçilir. Boş bırakılırsa durum Belirtilmedi sayılır."],
        [S.Dersler.Ad, S.Sira, "İsteğe bağlı", "En az 1, tekrarsız tam sayı. Ya bütün derslerde dolu ya hepsinde boş olmalıdır."],
        [S.Dersler.Ad, S.DersIcerigi, "İsteğe bağlı", "Düz metin."],
        [S.Dersler.Ad, S.TeorikSaat, "İsteğe bağlı", "Haftalık ders saati; 0 veya daha büyük tam sayı."],
        [S.Dersler.Ad, S.UygulamaSaat, "İsteğe bağlı", "Haftalık uygulama saati; 0 veya daha büyük tam sayı."],
        [S.SecmeliHavuzlar.Ad, S.HavuzKodu, "Zorunlu", $"En fazla {SatirDogrulayici.HavuzKoduEnUzun} karakter; sayfada tekrar edemez."],
        [S.SecmeliHavuzlar.Ad, S.HavuzAdi, "Zorunlu", $"En fazla {SatirDogrulayici.HavuzAdiEnUzun} karakter."],
        [S.SecmeliHavuzlar.Ad, S.HavuzTuru, "Zorunlu", "Listeden seçilir."],
        [S.SecimKurallari.Ad, S.HavuzKodu, "Zorunlu", "Seçmeli Havuzlar sayfasında bulunmalıdır."],
        [S.SecimKurallari.Ad, S.Yariyil, "Zorunlu", $"{MufredatKurallari.EnAzYariyil}–{MufredatKurallari.EnFazlaYariyil} arası tam sayı."],
        [S.SecimKurallari.Ad, S.SecimSayisi, "Zorunlu", "O yarıyılda bu havuzdan seçilecek ders sayısı; en az 1."],
        [S.SecimKurallari.Ad, S.YuvaKredisi, "İsteğe bağlı", "Kredi ile aynı biçim."],
        [S.SecimKurallari.Ad, S.YuvaAkts, "İsteğe bağlı", "AKTS ile aynı biçim."],
        [S.SecimKurallari.Ad, S.Sira, "İsteğe bağlı", "En az 1; aynı havuz ve yarıyılda tekrar edemez. Hepsi boşsa satır sırası kullanılır."],
        [S.HavuzDersleri.Ad, S.HavuzKodu, "Zorunlu", "Seçmeli Havuzlar sayfasında bulunmalıdır."],
        [S.HavuzDersleri.Ad, S.DersKodu, "Zorunlu", "Dersler sayfasında bulunmalı ve seçmeli olmalıdır. Aynı havuz–ders çifti tekrar edemez."],
    ];

    public static byte[] Olustur(MufredatReferanslari referanslar)
    {
        ArgumentNullException.ThrowIfNull(referanslar);
        using var kitap = new XLWorkbook();

        var mufredat = kitap.AddWorksheet(S.MufredatSayfasi);
        Basliklar(mufredat, [S.AlanBasligi, S.DegerBasligi]);
        for (var i = 0; i < S.MufredatAlanlari.Count; i++) mufredat.Cell(i + 2, 1).Value = S.MufredatAlanlari[i];
        mufredat.Column(1).Width = 24;
        mufredat.Column(2).Width = 60;

        foreach (var sablon in S.TabloSayfalari)
        {
            var sayfa = kitap.AddWorksheet(sablon.Ad);
            Basliklar(sayfa, sablon.Sutunlar.Select(s => s.Ad).ToList());
            for (var i = 0; i < sablon.Sutunlar.Count; i++)
            {
                var ad = sablon.Sutunlar[i].Ad;
                var sutun = sayfa.Column(i + 1);
                sutun.Width = ad is S.DersAdi or S.HavuzAdi ? 40 : ad == S.DersIcerigi ? 60 : 16;
                // Metin biçimi: Excel "007" gibi kodlardaki sıfırları silmez ve kodları tarihe çevirmez.
                if (MetinSutunlari.Contains(ad)) sutun.Style.NumberFormat.Format = "@";
            }
        }

        var aciklama = AciklamaSayfasi(kitap);
        Liste(kitap, aciklama, 6, S.Dersler, S.OgretimDili, referanslar.OgretimDilleri.Select(o => o.Ad));
        Liste(kitap, aciklama, 7, S.Dersler, S.DersTuru, ListeSecenekleri.DersTurleri.Select(t => t.Ad));
        Liste(kitap, aciklama, 8, S.Dersler, S.YazOkulu, ListeSecenekleri.YazOkuluDurumlari.Select(d => d.Ad));
        Liste(kitap, aciklama, 9, S.SecmeliHavuzlar, S.HavuzTuru, referanslar.HavuzTurleri.Select(h => h.Ad));

        using var akis = new MemoryStream();
        kitap.SaveAs(akis);
        return akis.ToArray();
    }

    private static IXLWorksheet AciklamaSayfasi(XLWorkbook kitap)
    {
        var sayfa = kitap.AddWorksheet(S.AciklamaSayfasi);
        Basliklar(sayfa, ["Sayfa", "Sütun / alan", "Zorunluluk", "Kural"]);
        for (var i = 0; i < Kurallar.Length; i++)
        {
            for (var j = 0; j < Kurallar[i].Length; j++) sayfa.Cell(i + 2, j + 1).Value = Kurallar[i][j];
        }

        string[] notlar =
        [
            "Sayfa ve sütun adlarını değiştirmeyin; sütunların sırası önemli değildir. İlk satır başlıktır.",
            "Tek bir hata varsa hiçbir şey kaydedilmez. Bu sayfa içe aktarmada okunmaz.",
            "Sağdaki değer listeleri açılır listelerin kaynağıdır; bu sayfayı silmeyin.",
        ];
        for (var i = 0; i < notlar.Length; i++) sayfa.Cell(Kurallar.Length + 3 + i, 1).Value = notlar[i];

        sayfa.Column(1).Width = 18;
        sayfa.Column(2).Width = 18;
        sayfa.Column(3).Width = 14;
        sayfa.Column(4).Width = 90;
        return sayfa;
    }

    // Değerleri Açıklama sayfasına yazar ve sütunun veri satırlarına bu aralığa bağlı açılır liste ekler.
    private static void Liste(XLWorkbook kitap, IXLWorksheet aciklama, int listeSutunu, SablonSayfasi sablon, string sutunAdi,
        IEnumerable<string> degerler)
    {
        aciklama.Cell(1, listeSutunu).Value = sutunAdi;
        aciklama.Cell(1, listeSutunu).Style.Font.SetBold();
        aciklama.Column(listeSutunu).Width = 16;
        var son = 1;
        foreach (var deger in degerler) aciklama.Cell(++son, listeSutunu).Value = deger;
        if (son == 1) return; // Referans listesi boşsa bağlanacak değer yoktur.

        var sutun = sablon.Sutunlar.Select((s, i) => (s.Ad, No: i + 1)).Single(s => s.Ad == sutunAdi).No;
        var kural = kitap.Worksheet(sablon.Ad).Range(2, sutun, ExcelOkuyucu.EnFazlaSatir, sutun).CreateDataValidation();
        kural.List(aciklama.Range(2, listeSutunu, son, listeSutunu), true);
        kural.IgnoreBlanks = true;
        kural.ShowErrorMessage = true;
        kural.ErrorTitle = sutunAdi;
        kural.ErrorMessage = "Listedeki değerlerden birini seçin.";
    }

    private static void Basliklar(IXLWorksheet sayfa, IReadOnlyList<string> basliklar)
    {
        for (var i = 0; i < basliklar.Count; i++) sayfa.Cell(1, i + 1).Value = basliklar[i];
        sayfa.Row(1).Style.Font.SetBold();
        sayfa.SheetView.FreezeRows(1);
    }
}
