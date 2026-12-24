using System.Globalization;

namespace Intibak.Web.Services.YazOkulu;

/// <summary>
/// Web sitesinde yayımlanan listedeki kimlik maskeleme (Yönerge Md. 20, 31). Biçim resmî olarak verilmedi (Karar Y-13,
/// geçici); KVKK birimi onaylamadan liste yayımlanmamalıdır. Küçük listede maskeli satır da kişiyi tanıtabilir.
/// </summary>
public static class ListeMaskeleme
{
    private const string Yildiz = "**";

    /// <summary>231201001 → 23*****01. Altı karakterden kısa numarada hiçbir hane gösterilmez.</summary>
    public static string Numara(string? numara)
    {
        var n = numara?.Trim() ?? "";
        return n.Length < 6 ? new string('*', Math.Max(n.Length, 3)) : $"{n[..2]}{new string('*', n.Length - 4)}{n[^2..]}";
    }

    /// <summary>Her adın yalnızca ilk harfi: "Şule İnce Ak" → "Ş** İ** A**". Yıldız sayısı sabittir, ad uzunluğunu göstermez.</summary>
    public static string AdSoyad(string? adSoyad)
    {
        var parcalar = (adSoyad ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return parcalar.Length == 0 ? Yildiz : string.Join(' ', parcalar.Select(p => StringInfo.GetNextTextElement(p) + Yildiz));
    }
}
