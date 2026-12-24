using Intibak.Web.Domain;

namespace Intibak.Web.Services.Komisyon;

/// <summary>
/// Kaydedilmek istenen bir eşleştirme. <see cref="EslestirmeId"/> değiştirmede doludur, eklemede boştur.
/// </summary>
public sealed record EslestirmeTalebi(int? EslestirmeId, IReadOnlyList<int> KaynakIdleri, IReadOnlyList<int> HedefIdleri, MuafiyetKarari? Karar);

/// <summary>Doğrulamanın başvurudan okunan bağlamı.</summary>
/// <param name="TalepEdilenIdler">Öğrencinin muafiyet talep ettiği transkript dersleri.</param>
/// <param name="TranskriptKodlari">Başvurunun transkript dersleri (kimlik → kod); hata metinleri için.</param>
/// <param name="MufredatDersleri">Başvurunun müfredatındaki dersler (kimlik → kod).</param>
/// <param name="DigerKaynaklar">Bu eşleştirme dışındaki eşleştirmelerde kullanılan transkript dersleri.</param>
/// <param name="DigerHedefler">Bu eşleştirme dışındaki eşleştirmelerde kullanılan bölüm dersleri.</param>
public sealed record EslestirmeBaglami(
    IReadOnlySet<int> TalepEdilenIdler,
    IReadOnlyDictionary<int, string> TranskriptKodlari,
    IReadOnlyDictionary<int, string> MufredatDersleri,
    IReadOnlySet<int> DigerKaynaklar,
    IReadOnlySet<int> DigerHedefler);

/// <summary>
/// Bir eşleştirmenin kaydedilmeden önceki denetimi (Md. 13–14; B6 kararları 4–5, 21). Veritabanına bağlı değildir.
/// Veritabanı kısıtları (bileşik yabancı anahtarlar, benzersiz indeksler) aynı kuralların bir kısmını ayrıca korur;
/// biçim kuralları (1:2'de en fazla iki hedef, 1:0'da sıfır hedef) yalnızca burada denetlenir.
/// </summary>
public static class EslestirmeDogrulamasi
{
    public static IReadOnlyList<string> Hatalar(EslestirmeTalebi talep, EslestirmeBaglami baglam)
    {
        var hatalar = new List<string>();
        string Kaynak(int id) => baglam.TranskriptKodlari.GetValueOrDefault(id, $"#{id}");
        string Hedef(int id) => baglam.MufredatDersleri.GetValueOrDefault(id, $"#{id}");

        var kaynaklar = talep.KaynakIdleri;
        var hedefler = talep.HedefIdleri;

        if (kaynaklar.Count == 0) hatalar.Add("Eşleştirmede en az bir öğrenci dersi olmalı.");
        if (kaynaklar.Distinct().Count() != kaynaklar.Count) hatalar.Add("Aynı öğrenci dersi eşleştirmede birden fazla kez seçilmiş.");
        if (hedefler.Distinct().Count() != hedefler.Count) hatalar.Add("Aynı bölüm dersi eşleştirmede birden fazla kez seçilmiş.");

        // Biçim (Md. 13): 1:1, 1:2, N:1 ve karşılığı olmayan ders (1:0); başka biçim yok.
        if (kaynaklar.Count == 1 && hedefler.Count > IntibakKurallari.EnFazlaHedef)
        {
            hatalar.Add($"Bir ders en fazla {IntibakKurallari.EnFazlaHedef} bölüm dersine sayılabilir (1:2).");
        }
        else if (kaynaklar.Count >= 2 && hedefler.Count != 1)
        {
            hatalar.Add("Birden fazla ders yalnızca tek bir bölüm dersine sayılabilir (N:1); karşılığı olmayan ders tek tek kapatılır.");
        }

        foreach (var id in kaynaklar.Distinct())
        {
            if (!baglam.TranskriptKodlari.ContainsKey(id)) hatalar.Add($"#{id}: öğrencinin transkript dersleri arasında değil.");
            else if (!baglam.TalepEdilenIdler.Contains(id)) hatalar.Add($"{Kaynak(id)}: öğrencinin muafiyet talep ettiği dersler arasında değil.");
            else if (baglam.DigerKaynaklar.Contains(id)) hatalar.Add($"{Kaynak(id)}: başka bir eşleştirmede kullanılmış.");
        }

        foreach (var id in hedefler.Distinct())
        {
            if (!baglam.MufredatDersleri.ContainsKey(id)) hatalar.Add($"#{id}: başvurunun müfredatındaki dersler arasında değil.");
            else if (baglam.DigerHedefler.Contains(id)) hatalar.Add($"{Hedef(id)}: başka bir eşleştirmede kullanılmış.");
        }

        // Karşılığı olmayan ders yalnızca "Muaf değil" olarak kapatılır; karar sonradan da girilebilir.
        if (talep.Karar is { } karar && kaynaklar.Count == 1 && hedefler.Count == 0 && karar != MuafiyetKarari.MuafDegil)
        {
            hatalar.Add("Karşılığı olmayan ders yalnızca “Muaf değil” olarak kapatılır.");
        }
        if (talep.Karar is { } k && !Enum.IsDefined(k)) hatalar.Add("Geçersiz karar.");

        return hatalar;
    }
}
