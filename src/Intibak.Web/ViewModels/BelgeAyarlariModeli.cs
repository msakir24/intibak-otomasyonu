using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Intibak.Web.Services.Ciktilar;

namespace Intibak.Web.ViewModels;

public sealed class BelgeAyarlariForm
{
    public string? Surum { get; set; }
    public string? Baslik { get; set; }
    public string? Govde { get; set; }
    public string? Imza { get; set; }
    public string? Ekler { get; set; }
    public List<KomisyonUyesiForm> Uyeler { get; set; } = [];

    public static BelgeAyarlariForm Olustur(BelgeAyarlariIcerigi icerik, string? surum) => new()
    {
        Surum = surum,
        Baslik = icerik.Sablon.Baslik,
        Govde = icerik.Sablon.Govde,
        Imza = icerik.Sablon.Imza,
        Ekler = icerik.Sablon.Ekler,
        Uyeler = icerik.Uyeler.Select(u => new KomisyonUyesiForm
        {
            Unvan = u.Unvan, AdSoyad = u.AdSoyad, Baskan = u.Baskan, Eposta = u.Eposta,
        }).ToList(),
    };

    public (BelgeAyarlariIcerigi Icerik, IReadOnlyList<string> Hatalar) Dogrula(bool uyeZorunlu)
    {
        var hatalar = new List<string>();
        string SablonMetni(string? deger, int sinir, string alan)
        {
            var metin = (deger ?? "").ReplaceLineEndings("\n").Trim();
            if (!BelgeSablonu.GecerliMi(metin, sinir))
                hatalar.Add($"{alan} için en fazla {sinir} karakter düz metin girin ve listelenen değişkenleri kullanın.");
            return metin;
        }

        var sablon = new BelgeSablonu(SablonMetni(Baslik, BelgeSablonu.BaslikSiniri, "Başlık"),
            SablonMetni(Govde, BelgeSablonu.GovdeSiniri, "Gövde"),
            SablonMetni(Imza, BelgeSablonu.ImzaSiniri, "İmza"),
            SablonMetni(Ekler, BelgeSablonu.EklerSiniri, "Ekler"));
        if (!sablon.Imza.Contains(BelgeSablonu.BaskanDegiskeni, StringComparison.Ordinal))
            hatalar.Add($"İmza alanında {BelgeSablonu.BaskanDegiskeni} değişkeni bulunmalıdır.");

        var uyeler = new List<KomisyonImzasi>();
        var adlar = new HashSet<string>(StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), true));
        var epostalar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var epostaDogrulayici = new EmailAddressAttribute();
        if (Uyeler.Count > BelgeAyarlariIcerigi.UyeSiniri)
            hatalar.Add($"En fazla {BelgeAyarlariIcerigi.UyeSiniri} komisyon üyesi girilebilir.");
        foreach (var uye in Uyeler.Take(BelgeAyarlariIcerigi.UyeSiniri))
        {
            var unvan = uye.Unvan?.Trim() ?? "";
            var ad = uye.AdSoyad?.Trim() ?? "";
            var eposta = uye.Eposta?.Trim() ?? "";
            if (!uyeZorunlu && unvan.Length == 0 && ad.Length == 0 && eposta.Length == 0)
                continue;

            uyeler.Add(new(unvan, ad, uye.Baskan, eposta));
            if (!MetinGecerli(unvan, KomisyonUyesiForm.UnvanSiniri) || !MetinGecerli(ad, KomisyonUyesiForm.AdSiniri)
                || !MetinGecerli(eposta, KomisyonUyesiForm.EpostaSiniri) || eposta.Any(char.IsWhiteSpace)
                || !epostaDogrulayici.IsValid(eposta))
                hatalar.Add($"{uyeler.Count}. üye için unvan, ad soyad ve geçerli bir e-posta adresi girin.");
            else if (!adlar.Add(ad) || !epostalar.Add(eposta))
                hatalar.Add($"{uyeler.Count}. üyenin adı veya e-posta adresi listede tekrar ediyor.");
        }
        if ((uyeZorunlu || uyeler.Count > 0) && uyeler.Count(u => u.Baskan) != 1)
            hatalar.Add("Komisyon için tam olarak bir başkan seçin.");

        return (new(sablon, uyeler), hatalar);
    }

    private static bool MetinGecerli(string deger, int sinir) =>
        deger.Length > 0 && deger.Length <= sinir && !deger.Any(c => char.IsControl(c) || c is '<' or '>');
}

public sealed class KomisyonUyesiForm
{
    public const int UnvanSiniri = 50;
    public const int AdSiniri = 120;
    public const int EpostaSiniri = 254;

    public string? Unvan { get; set; }
    public string? AdSoyad { get; set; }
    public bool Baskan { get; set; }
    public string? Eposta { get; set; }
}

public sealed record BelgeAyarlariModeli(BelgeAyarlariForm Form, BelgeSablonu Onizleme, bool Duzenleyebilir);
