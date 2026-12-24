using System.Globalization;
using System.Text;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services.Ciktilar;

public static class BasvuruListesiCsv
{
    /// <summary>CSV ve Excel listesinin ortak sütunları.</summary>
    internal static readonly string[] Sutunlar = ["Başvuru no", "Öğrenci no", "Ad soyad", "Geldiği üniversite", "Gönderildi", "Durum"];

    internal static string?[] Alanlar(ListeSatiri s) =>
    [
        s.BasvuruNo, s.OgrenciNo, s.AdSoyad, s.GeldigiUniversite,
        s.GonderilmeZamani is { } gonderilme ? TurkiyeZamani.Tarih(gonderilme) : null, s.Durum,
    ];

    public static byte[] Olustur(BasvuruListesiViewModel liste)
    {
        var metin = new StringBuilder().AppendJoin(';', Sutunlar).Append("\r\n");
        foreach (var s in liste.Satirlar) metin.AppendJoin(';', Alanlar(s).Select(Hucre)).Append("\r\n");

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(metin.ToString())];
    }

    private static string Hucre(string? deger)
    {
        var metin = (deger ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        var baslangic = metin.TrimStart();
        // E-tablo uygulamalarında kullanıcı verisi formül olarak çalıştırılmamalı.
        if (baslangic.TrimStart('\uFEFF').TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')
            metin = "'" + metin;
        return "\"" + metin.Replace("\"", "\"\"") + "\"";
    }
}
