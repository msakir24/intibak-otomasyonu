namespace Intibak.Web.Services.YapayZeka;

/// <summary>İçeriği olan bir bölüm dersi.</summary>
public sealed record KarsilastirmaDersi(int Id, string Kod, string Ad, string Icerik);

/// <summary>Eşleştirme önerisinde sıralanacak bölüm dersi; içerik boş olabilir.</summary>
public sealed record OneriDersi(int Id, string Ad, string? Icerik);

/// <summary>Bölüm dersinin bir konusu ve karşı metinde ona en yakın konu. Yakın olmak, karşılandığı anlamına gelmez.</summary>
public sealed record KonuEslesmesi(string BolumKonusu, string KarsiKonu);

/// <summary>Puan taşımaz: ekranda yalnızca sıra gösterilir.</summary>
public sealed record IcerikKarsilastirmaSonucu(
    IReadOnlyList<KarsilastirmaDersi> EnYakinlar,
    KarsilastirmaDersi Secilen,
    IReadOnlyList<KonuEslesmesi> Konular,
    bool KonularKisaltildi);

/// <summary>
/// Yapıştırılan karşı ders içeriğini müfredat dersleriyle karşılaştırır (AŞ9.2). Yalnızca öneridir: veritabanına
/// bağlı değildir, hiçbir şey yazmaz, eşik veya "karşılanıyor" hükmü üretmez. Tek örnek olarak kaydedilir: aynı anda
/// bir karşılaştırma hesaplanır ve bölüm derslerinin gömmeleri metin özetine göre saklanır (<see cref="GommeOnbellegi"/>).
/// Yapıştırılan metnin gömmesi saklanmaz. Eşleştirme önerisinin sıralaması da (AŞ9.3) aynı sırayı ve belleği kullanır.
/// </summary>
public sealed class IcerikKarsilastirmaServisi(IMetinGomucu gomucu, ILogger<IcerikKarsilastirmaServisi>? gunluk = null)
{
    public const int EnFazlaMetinUzunlugu = 20_000;
    public const int SiralamaSayisi = 5;

    /// <summary>Her iki metinde de en fazla bu kadar konu karşılaştırılır (süre sınırlı kalsın diye).</summary>
    public const int EnFazlaKonu = 80;

    private readonly SemaphoreSlim _sira = new(1, 1);
    private readonly GommeOnbellegi _bolumGommeleri = new(gomucu.OnbellekDosyasi, gunluk);

    /// <param name="dersler">Boş olmamalı.</param>
    /// <param name="secilenDersId">Konuları gösterilecek ders; boşsa veya listede yoksa en yakın ders.</param>
    /// <returns>Model kullanılamıyorsa <c>null</c>.</returns>
    public async Task<IcerikKarsilastirmaSonucu?> KarsilastirAsync(string karsiMetin, IReadOnlyList<KarsilastirmaDersi> dersler,
        int? secilenDersId, CancellationToken iptal)
    {
        await _sira.WaitAsync(iptal);
        try
        {
            var karsiKonular = KonuAyirici.Ayir(karsiMetin);
            if (gomucu.Gom(SiralamaMetni(karsiKonular, karsiMetin)) is not { } karsi) return null;

            if (Sirala(karsi, dersler, d => IcerikMetni(d.Icerik), iptal) is not { } siralama) return null;
            var secilen = siralama.FirstOrDefault(d => d.Id == secilenDersId) ?? siralama[0];

            var bolumKonulari = KonuAyirici.Ayir(secilen.Icerik);
            var kisaltildi = bolumKonulari.Count > EnFazlaKonu || karsiKonular.Count > EnFazlaKonu;

            var karsiVektorler = new List<(string Konu, float[] Vektor)>();
            foreach (var konu in karsiKonular.Take(EnFazlaKonu))
            {
                iptal.ThrowIfCancellationRequested();
                if (gomucu.Gom(konu) is not { } vektor) return null;
                karsiVektorler.Add((konu, vektor));
            }

            var eslesmeler = new List<KonuEslesmesi>();
            foreach (var konu in karsiVektorler.Count == 0 ? [] : bolumKonulari.Take(EnFazlaKonu))
            {
                iptal.ThrowIfCancellationRequested();
                if (BolumGommesi(konu) is not { } vektor) return null;
                eslesmeler.Add(new KonuEslesmesi(konu, karsiVektorler.MaxBy(k => Nokta(vektor, k.Vektor)).Konu));
            }

            return new IcerikKarsilastirmaSonucu(siralama.Take(SiralamaSayisi).ToList(), secilen, eslesmeler, kisaltildi);
        }
        finally
        {
            _bolumGommeleri.Kaydet();
            _sira.Release();
        }
    }

    /// <summary>
    /// Karşı derse en yakın bölüm derslerinin kimlikleri, en yakından başlayarak (AŞ9.3). İçerik metni verilirse içeriği
    /// olan dersler içerikle sıralanır. Verilmezse karşı dersin adı hem bölüm dersi adlarıyla hem içerikleriyle
    /// karşılaştırılır ve iki sıra birleştirilir. Sonuç öneridir: her zaman bir ders döner, karşılığı olduğu anlamına
    /// gelmez; bu yüzden puan dışarı verilmez.
    /// </summary>
    /// <returns>Model kullanılamıyorsa <c>null</c>.</returns>
    public async Task<IReadOnlyList<int>?> EnYakinlarAsync(string karsiAd, string? karsiIcerik, IReadOnlyList<OneriDersi> dersler,
        CancellationToken iptal)
    {
        await _sira.WaitAsync(iptal);
        try
        {
            var icerikVar = !string.IsNullOrWhiteSpace(karsiIcerik);
            var icerikliler = dersler.Where(d => KarsilastirilabilirMi(d.Icerik)).ToList();
            if ((icerikVar ? icerikliler : dersler).Count == 0) return [];

            if (gomucu.Gom(icerikVar ? IcerikMetni(karsiIcerik!) : karsiAd) is not { } karsi) return null;
            if (Sirala(karsi, icerikliler, d => IcerikMetni(d.Icerik!), iptal) is not { } sira) return null;
            if (!icerikVar)
            {
                if (Sirala(karsi, dersler, d => DersAdi.ModelMetni(d.Ad), iptal) is not { } adSirasi) return null;
                sira = Birlestir(adSirasi, sira);
            }
            return sira.Take(SiralamaSayisi).Select(d => d.Id).ToList();
        }
        finally
        {
            _bolumGommeleri.Kaydet();
            _sira.Release();
        }
    }

    // Ad ve içerik puanları ayrı ölçekte olduğu için puanlar değil sıralar birleştirilir (1 / (1 + sıra) toplamı): bir
    // sıralamada birinci olan ders, ötekinde geride olsa da öne çıkar. İçeriği olmayan ders iki kez ad sırasını alır.
    // Ölçüm: docs/AS9-Yapay-Zeka-Plani.md §8.
    private static List<OneriDersi> Birlestir(List<OneriDersi> adSirasi, List<OneriDersi> icerikSirasi)
    {
        var icerikYeri = icerikSirasi.Select((d, i) => (d.Id, Yer: i + 1)).ToDictionary(x => x.Id, x => x.Yer);
        return adSirasi.Select((d, i) => (Ders: d, Ad: i + 1))
            .OrderByDescending(x => 1.0 / (1 + x.Ad) + 1.0 / (1 + icerikYeri.GetValueOrDefault(x.Ders.Id, x.Ad)))
            .Select(x => x.Ders).ToList();
    }

    /// <summary>Konusu olmayan içerik (ör. bütün haftalar "-") karşılaştırılamaz; sıralamaya girmez.</summary>
    public static bool KarsilastirilabilirMi(string? icerik) =>
        !string.IsNullOrWhiteSpace(icerik) && KonuAyirici.Ayir(icerik).Count > 0;

    private List<T>? Sirala<T>(float[] karsi, IReadOnlyList<T> dersler, Func<T, string> metin, CancellationToken iptal)
    {
        var puanlar = new List<(T Ders, float Puan)>(dersler.Count);
        foreach (var ders in dersler)
        {
            iptal.ThrowIfCancellationRequested();
            if (BolumGommesi(metin(ders)) is not { } vektor) return null;
            puanlar.Add((ders, Nokta(karsi, vektor)));
        }
        return puanlar.OrderByDescending(p => p.Puan).Select(p => p.Ders).ToList();
    }

    private static string IcerikMetni(string icerik) => SiralamaMetni(KonuAyirici.Ayir(icerik), icerik);

    // Sıralamada metnin bütünü, konu listesi olarak gömülür (ölçümdeki girdi biçimi): amaç ve öğrenim çıktısı
    // paragrafları karışmaz, uzun içerik model sınırında kesilmez, hesap da kısalır. Konu ayrılamazsa metnin kendisi.
    private static string SiralamaMetni(IReadOnlyList<string> konular, string metin) =>
        konular.Count == 0 ? metin : string.Join(", ", konular);

    private float[]? BolumGommesi(string metin) => _bolumGommeleri.GetirVeyaHesapla(metin, gomucu.Gom);

    private static float Nokta(float[] a, float[] b)
    {
        float toplam = 0;
        for (var i = 0; i < a.Length; i++) toplam += a[i] * b[i];
        return toplam;
    }
}
