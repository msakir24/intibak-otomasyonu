using System.Globalization;

namespace Intibak.Web.Services.Obis;

/// <summary>Headbar'da gösterilecek GANO: <c>GANO {Deger} · {Kaynak}</c>. Gösterilecek bir şey yoksa hiç oluşturulmaz.</summary>
public sealed record GanoGosterimi(string Deger, string Kaynak);

/// <summary>
/// Kaynaktan gelen GANO'yu headbar için hazırlar. Karar: geçerli ve kaynağı bilinen değer gösterilir, geri kalan her durum
/// (kaynak kapalı, değer yok, hata, zaman aşımı, geçersiz değer) alanı hiç göstermeme demektir; tire, "yok" yazısı veya
/// tahmin edilen bir değer görünmez.
/// </summary>
public static class GanoGosterimiHazirlayici
{
    public const decimal EnDusuk = 0m;

    /// <summary>Selçuk Üniversitesi not ortalaması 4'lük sistemdedir; üstündeki değer kaynak hatası sayılır.</summary>
    public const decimal EnYuksek = 4m;

    /// <summary>Headbar her sayfada çizildiği için yavaş bir kaynak sayfayı bekletmemeli.</summary>
    public static readonly TimeSpan VarsayilanZamanAsimi = TimeSpan.FromSeconds(2);

    private static readonly CultureInfo Kultur = CultureInfo.GetCultureInfo("tr-TR");

    public static async Task<GanoGosterimi?> HazirlaAsync(
        IOgrenciBilgiKaynagi? kaynak, string ogrenciNo, CancellationToken iptal, TimeSpan? zamanAsimi = null)
    {
        if (kaynak is null || string.IsNullOrWhiteSpace(ogrenciNo)) return null;

        using var sinir = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        sinir.CancelAfter(zamanAsimi ?? VarsayilanZamanAsimi);

        GanoSonucu? sonuc;
        try
        {
            sonuc = await kaynak.GanoGetirAsync(ogrenciNo, sinir.Token);
        }
        catch (OperationCanceledException) when (!iptal.IsCancellationRequested)
        {
            return null; // zaman aşımı: headbar GANO'suz çizilir
        }
        catch (Exception) when (!iptal.IsCancellationRequested)
        {
            return null; // kaynak hatası headbar'ı (dolayısıyla sayfayı) düşürmez
        }

        return Bicimle(sonuc);
    }

    /// <summary>Saf biçimleme: yalnızca <see cref="GanoDurumu.Alindi"/>, 0–4 aralığında değer ve adı olan kaynak gösterilir.</summary>
    public static GanoGosterimi? Bicimle(GanoSonucu? sonuc)
    {
        if (sonuc is not { Durum: GanoDurumu.Alindi, Gano: { } gano }) return null;
        if (gano < EnDusuk || gano > EnYuksek) return null;
        if (string.IsNullOrWhiteSpace(sonuc.KaynakAdi)) return null; // kaynağı söylenemeyen değer gösterilmez

        return new GanoGosterimi(gano.ToString("0.00", Kultur), sonuc.KaynakAdi.Trim());
    }
}
