using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Intibak.Tests.Yetkilendirme;
using Intibak.Web.Domain;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Intibak.Tests.Panel;

internal static class SqlKomisyonWebAkisi
{
    public static async Task DogrulaAsync(HttpClient istemci, int basvuruId, int taslakId, int dersId,
        string komisyonNo, CancellationToken iptal)
    {
        var adres = $"/Bolum/Basvurular/Ayrinti/{basvuruId}";
        var saltOkunur = await SayfaAsync(Roller.BolumBaskani);
        Assert.Contains("Komisyon değerlendirmesi", WebUtility.HtmlDecode(saltOkunur));
        Assert.DoesNotContain("name=\"SurumDamgasi\"", saltOkunur);

        var ilkSayfa = await SayfaAsync(Roller.KomisyonUyesi);
        var surum = Alan(ilkSayfa, "SurumDamgasi");
        var eslestirme = Alan(ilkSayfa, "EslestirmeId");
        var son = await KaydetAsync("EslestirmeSil", ilkSayfa, new() { ["eslestirmeId"] = eslestirme });
        Assert.Contains("Eşleştirme kaldırıldı.", WebUtility.HtmlDecode(son));

        son = await KaydetAsync("EslestirmeKaydet", son, new()
        {
            ["KaynakIdleri"] = dersId.ToString(CultureInfo.InvariantCulture),
            ["Karar"] = ((byte)MuafiyetKarari.MuafDegil).ToString(CultureInfo.InvariantCulture),
        });
        Assert.Contains("Eşleştirme kaydedildi.", WebUtility.HtmlDecode(son));
        Assert.NotEqual(surum, Alan(son, "SurumDamgasi"));

        son = await KaydetAsync("EslestirmeKaydet", son, new()
        {
            ["EslestirmeId"] = Alan(son, "EslestirmeId"),
            ["KaynakIdleri"] = dersId.ToString(CultureInfo.InvariantCulture),
            ["Karar"] = ((byte)MuafiyetKarari.MuafDegil).ToString(CultureInfo.InvariantCulture),
        });
        Assert.Contains("Eşleştirme kaydedildi.", WebUtility.HtmlDecode(son));

        son = await KaydetAsync("KararGir", son, new()
        {
            ["EslestirmeId"] = Alan(son, "EslestirmeId"),
            ["Karar"] = ((byte)MuafiyetKarari.MuafDegil).ToString(CultureInfo.InvariantCulture),
        });
        Assert.Contains("Karar kaydedildi.", WebUtility.HtmlDecode(son));
        son = await KaydetAsync("KomisyonNotuKaydet", son, new() { ["Not"] = "Sentetik web akışı notu" });
        Assert.Contains("Sentetik web akışı notu", WebUtility.HtmlDecode(son));

        using var taslakYaniti = await GonderAsync("KomisyonNotuKaydet", taslakId, son, new() { ["Not"] = "Test" });
        Assert.Equal(HttpStatusCode.NotFound, taslakYaniti.StatusCode);

        await KararDosyalariYokAsync();
        son = await KaydetAsync("KarariTamamla", son, new() { ["Yariyil"] = "1" });
        Assert.Contains("Komisyon değerlendirmesi hazır", WebUtility.HtmlDecode(son));
        using (var pdfAkisi = await KararDosyasiAsync("KararPdf", "application/pdf", "pdf"))
        using (var pdf = PdfDocument.Open(pdfAkisi))
        {
            var metin = string.Join(" ", pdf.GetPages().Select(sayfa => ContentOrderTextExtractor.GetText(sayfa)));
            Assert.Contains("SQL Test Öğrencisi Bir", metin);
            Assert.Contains("SQLT101", metin);
            Assert.Contains("Muaf değil", metin);
        }

        using (var excelAkisi = await KararDosyasiAsync("KararExcel",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "xlsx"))
        using (var excel = new XLWorkbook(excelAkisi))
        {
            var hucreler = excel.Worksheet("Komisyon Kararı").CellsUsed().Select(hucre => hucre.GetString()).ToArray();
            Assert.Contains(hucreler, deger => deger.Contains("SQL Test Öğrencisi Bir", StringComparison.Ordinal));
            Assert.Contains(hucreler, deger => deger.Contains("SQLT101", StringComparison.Ordinal));
            Assert.Contains("Muaf değil", hucreler);
        }

        son = await KaydetAsync("KarariYenidenAc", son, new());
        Assert.Contains("Karar yeniden incelemeye açıldı.", WebUtility.HtmlDecode(son));
        await KararDosyalariYokAsync();

        async Task KararDosyalariYokAsync()
        {
            foreach (var eylem in new[] { "KararPdf", "KararExcel" })
            {
                using var istek = Istek(HttpMethod.Get, $"/Bolum/Basvurular/{eylem}/{basvuruId}", Roller.KomisyonUyesi);
                using var yanit = await istemci.SendAsync(istek, iptal);
                Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
            }
        }

        async Task<MemoryStream> KararDosyasiAsync(string eylem, string medyaTuru, string uzanti)
        {
            using var istek = Istek(HttpMethod.Get, $"/Bolum/Basvurular/{eylem}/{basvuruId}", Roller.KomisyonUyesi);
            using var yanit = await istemci.SendAsync(istek, iptal);
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            Assert.True(yanit.Headers.CacheControl?.NoStore);
            Assert.Contains($"/Bolum/Basvurular/{eylem}/{basvuruId}", son);
            Assert.Equal(medyaTuru, yanit.Content.Headers.ContentType?.MediaType);
            var indirme = yanit.Content.Headers.ContentDisposition;
            Assert.Equal("attachment", indirme?.DispositionType);
            Assert.Equal($"komisyon-karari-{basvuruId}.{uzanti}", indirme?.FileNameStar);
            return new MemoryStream(await yanit.Content.ReadAsByteArrayAsync(iptal));
        }

        async Task<string> SayfaAsync(string rol)
        {
            using var istek = Istek(HttpMethod.Get, adres, rol);
            using var yanit = await istemci.SendAsync(istek, iptal);
            Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
            return await yanit.Content.ReadAsStringAsync(iptal);
        }

        async Task<string> KaydetAsync(string eylem, string html, Dictionary<string, string> degerler)
        {
            using var yanit = await GonderAsync(eylem, basvuruId, html, degerler);
            Assert.Equal(HttpStatusCode.Redirect, yanit.StatusCode);
            Assert.Equal(adres, yanit.Headers.Location?.OriginalString);
            return await SayfaAsync(Roller.KomisyonUyesi);
        }

        async Task<HttpResponseMessage> GonderAsync(string eylem, int id, string html, Dictionary<string, string> degerler)
        {
            degerler["SurumDamgasi"] = Alan(html, "SurumDamgasi");
            degerler["__RequestVerificationToken"] = Alan(html, "__RequestVerificationToken");
            using var istek = Istek(HttpMethod.Post, $"/Bolum/Basvurular/{eylem}/{id}", Roller.KomisyonUyesi);
            istek.Content = new FormUrlEncodedContent(degerler);
            return await istemci.SendAsync(istek, iptal);
        }

        HttpRequestMessage Istek(HttpMethod yontem, string yol, string rol)
        {
            var istek = new HttpRequestMessage(yontem, yol);
            istek.Headers.Add(TestKimligi.NoBasligi, komisyonNo);
            istek.Headers.Add(TestKimligi.RolBasligi, rol);
            return istek;
        }
    }

    private static string Alan(string html, string ad)
    {
        var deger = Regex.Match(html, $"""<input\b[^>]*\bname="{Regex.Escape(ad)}"[^>]*\bvalue="([^"]+)"[^>]*>""");
        Assert.True(deger.Success, $"{ad} form alanı bulunamadı.");
        return WebUtility.HtmlDecode(deger.Groups[1].Value);
    }
}
