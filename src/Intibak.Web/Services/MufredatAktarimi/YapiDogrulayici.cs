namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Dosyanın yapısını şablona göre doğrular (proje notları §10): sayfaları ve sütunları adlarıyla bulur, eksik sayfa ve
/// sütunları, tekrarlanan başlıkları ve <c>Müfredat</c> sayfasının Alan/Değer biçimini denetler. Hücre değerleri burada
/// ayrıştırılmaz. Herhangi bir yapı hatası varsa sonuç null döner; satır doğrulaması yapılmaz, böylece eksik bir sütun
/// yüzlerce zincirleme satır hatası üretmez.
/// </summary>
public static class YapiDogrulayici
{
    public static AktarimYapisi? Dogrula(AktarimDosyasi dosya, AktarimBildirimleri bildirimler)
    {
        ArgumentNullException.ThrowIfNull(dosya);
        ArgumentNullException.ThrowIfNull(bildirimler);
        var oncekiHataSayisi = bildirimler.Hatalar.Count();

        TaninmayanSayfalariBildir(dosya, bildirimler);

        var mufredatKaynagi = SayfaBul(dosya, MufredatSablonu.MufredatSayfasi, bildirimler);
        var mufredatAlanlari = mufredatKaynagi is null ? null : MufredatSayfasiniOku(mufredatKaynagi, bildirimler);

        var tablolar = MufredatSablonu.TabloSayfalari
            .Select(sablon => SayfaBul(dosya, sablon.Ad, bildirimler) is { } kaynak ? TabloSayfasiniOku(kaynak, sablon, bildirimler) : null)
            .ToList();

        // İsteğe bağlı sayfa: yoksa sorun değildir; varsa diğer tablolar gibi yapısı denetlenir.
        var farkSablonu = MufredatSablonu.KaynakFarklari;
        var farkKaynagi = SayfaBul(dosya, farkSablonu.Ad, bildirimler, zorunlu: false);
        var farklar = farkKaynagi is null ? null : TabloSayfasiniOku(farkKaynagi, farkSablonu, bildirimler);

        if (bildirimler.Hatalar.Count() > oncekiHataSayisi || mufredatAlanlari is null || tablolar.Any(t => t is null)
            || (farkKaynagi is not null && farklar is null))
        {
            return null;
        }

        return new AktarimYapisi(mufredatAlanlari, tablolar[0]!, tablolar[1]!, tablolar[2]!, tablolar[3]!, farklar);
    }

    private static AktarimSayfasi? SayfaBul(AktarimDosyasi dosya, string ad, AktarimBildirimleri bildirimler, bool zorunlu = true)
    {
        var eslesenler = dosya.Sayfalar.Where(s => TurkceKarsilastirma.AdEsit(s.Ad, ad)).ToList();
        switch (eslesenler.Count)
        {
            case 1:
                return eslesenler[0];
            case 0:
                if (zorunlu) bildirimler.HataEkle(ad, null, null, $"'{ad}' sayfası bulunamadı.");
                return null;
            default:
                bildirimler.HataEkle(ad, null, null,
                    $"'{ad}' adına uyan birden fazla sayfa var ({string.Join(", ", eslesenler.Select(s => $"'{s.Ad}'"))}); hangisinin okunacağı belirsiz.");
                return null;
        }
    }

    // Açıklama sayfası bilerek okunmaz; şablonda olmayan diğer sayfalar, tanınmayan sütunlar gibi uyarıyla yok sayılır.
    private static void TaninmayanSayfalariBildir(AktarimDosyasi dosya, AktarimBildirimleri bildirimler)
    {
        string[] bilinenler =
        [
            MufredatSablonu.MufredatSayfasi, MufredatSablonu.AciklamaSayfasi,
            .. MufredatSablonu.TabloSayfalari.Select(s => s.Ad),
            MufredatSablonu.KaynakFarklari.Ad,
        ];

        foreach (var sayfa in dosya.Sayfalar.Where(s => !bilinenler.Any(b => TurkceKarsilastirma.AdEsit(s.Ad, b))))
        {
            bildirimler.UyariEkle(sayfa.Ad, null, null, "Şablonda olmayan sayfa; içe aktarmada yok sayılır.");
        }
    }

    private static TabloSayfasi? TabloSayfasiniOku(AktarimSayfasi kaynak, SablonSayfasi sablon, AktarimBildirimleri bildirimler)
    {
        var sutunlar = BasliklariEslestir(kaynak, sablon.Ad, sablon.Sutunlar.Select(s => s.Ad).ToList(), bildirimler);
        if (sutunlar is null) return null;

        var eksikVar = false;
        foreach (var sutun in sablon.Sutunlar.Where(s => s.Gerekli && !sutunlar.ContainsKey(s.Ad)))
        {
            bildirimler.HataEkle(sablon.Ad, kaynak.BaslikSatirNo, sutun.Ad, $"Zorunlu '{sutun.Ad}' sütunu bulunamadı.");
            eksikVar = true;
        }
        if (eksikVar) return null;

        return new TabloSayfasi(sablon.Ad, sutunlar, VeriSatirlari(kaynak, sutunlar.Values));
    }

    /// <summary>
    /// Alan / Değer biçimindeki sayfa. Tekrar eden alan hatadır; tanınmayan veya adı boş alan uyarıyla yok sayılır;
    /// <c>Müfredat adı</c> satırı yoksa hatadır. Değerin boş olup olmadığı satır doğrulamasında (B2.4) denetlenir.
    /// </summary>
    private static Dictionary<string, MufredatAlani>? MufredatSayfasiniOku(AktarimSayfasi kaynak, AktarimBildirimleri bildirimler)
    {
        const string sayfa = MufredatSablonu.MufredatSayfasi;
        var sutunlar = BasliklariEslestir(kaynak, sayfa, [MufredatSablonu.AlanBasligi, MufredatSablonu.DegerBasligi], bildirimler);
        if (sutunlar is null) return null;

        var eksikVar = false;
        foreach (var baslik in new[] { MufredatSablonu.AlanBasligi, MufredatSablonu.DegerBasligi }.Where(b => !sutunlar.ContainsKey(b)))
        {
            bildirimler.HataEkle(sayfa, kaynak.BaslikSatirNo, baslik, $"Zorunlu '{baslik}' sütunu bulunamadı.");
            eksikVar = true;
        }
        if (eksikVar) return null;

        var alanIndeksi = sutunlar[MufredatSablonu.AlanBasligi];
        var degerIndeksi = sutunlar[MufredatSablonu.DegerBasligi];
        var alanlar = new Dictionary<string, MufredatAlani>();
        var hataVar = false;

        foreach (var satir in VeriSatirlari(kaynak, sutunlar.Values))
        {
            var alanHucresi = satir.Hucre(alanIndeksi);
            if (alanHucresi.Tur == HucreTuru.Hata)
            {
                bildirimler.HataEkle(sayfa, satir.ExcelSatirNo, MufredatSablonu.AlanBasligi, alanHucresi.HataMesaji!);
                hataVar = true;
                continue;
            }

            var alanAdi = alanHucresi.Tur == HucreTuru.Metin ? TurkceKarsilastirma.Kirp(alanHucresi.Metin) : string.Empty;
            var sablonAdi = MufredatSablonu.MufredatAlanlari.FirstOrDefault(a => TurkceKarsilastirma.AdEsit(a, alanAdi));
            if (sablonAdi is null)
            {
                var mesaj = alanAdi.Length == 0
                    ? "Alan adı boş; satır yok sayılır."
                    : $"Şablonda olmayan '{alanAdi}' alanı yok sayılır.";
                bildirimler.UyariEkle(sayfa, satir.ExcelSatirNo, MufredatSablonu.AlanBasligi, mesaj);
                continue;
            }

            if (alanlar.TryGetValue(sablonAdi, out var ilk))
            {
                bildirimler.HataEkle(sayfa, satir.ExcelSatirNo, MufredatSablonu.AlanBasligi,
                    $"'{sablonAdi}' alanı birden fazla kez tanımlanmış (ilki satır {ilk.ExcelSatirNo}); hangisinin geçerli olduğu belirsiz.");
                hataVar = true;
                continue;
            }

            alanlar.Add(sablonAdi, new MufredatAlani(satir.Hucre(degerIndeksi), satir.ExcelSatirNo));
        }

        if (!alanlar.ContainsKey(MufredatSablonu.MufredatAdiAlani))
        {
            bildirimler.HataEkle(sayfa, null, MufredatSablonu.AlanBasligi, $"'{MufredatSablonu.MufredatAdiAlani}' alanı bulunamadı.");
            hataVar = true;
        }

        return hataVar ? null : alanlar;
    }

    /// <summary>
    /// Başlıkları şablon adlarıyla eşleştirir (kırpılmış, Türkçe kurallarla büyük/küçük harfe duyarsız).
    /// Aynı başlık birden fazla kez geçerse hata (null döner); tanınmayan başlık uyarıdır. Başlığı boş bir sütunda
    /// veri varsa veriler sessizce kaybolmasın diye uyarı verilir.
    /// </summary>
    private static Dictionary<string, int>? BasliklariEslestir(AktarimSayfasi kaynak, string sayfa,
        IReadOnlyList<string> sablonAdlari, AktarimBildirimleri bildirimler)
    {
        var sutunlar = new Dictionary<string, int>();
        var tekrarVar = false;

        var gruplar = kaynak.Basliklar
            .Select((baslik, indeks) => (Baslik: TurkceKarsilastirma.Kirp(baslik), Indeks: indeks))
            .GroupBy(b => b.Baslik, TurkceKarsilastirma.Karsilastirici);

        foreach (var grup in gruplar)
        {
            if (grup.Key.Length == 0)
            {
                foreach (var (_, indeks) in grup.Where(b => kaynak.Satirlar.Any(s => !s.Hucre(b.Indeks).BosMu)))
                {
                    bildirimler.UyariEkle(sayfa, kaynak.BaslikSatirNo, $"{indeks + 1}. sütun",
                        "Başlığı boş bir sütunda veri var; bu veriler yok sayılır.");
                }
                continue;
            }

            if (grup.Count() > 1)
            {
                bildirimler.HataEkle(sayfa, kaynak.BaslikSatirNo, grup.Key,
                    $"'{grup.Key}' başlığı sayfada {grup.Count()} kez geçiyor; hangi sütunun okunacağı belirsiz.");
                tekrarVar = true;
                continue;
            }

            var sablonAdi = sablonAdlari.FirstOrDefault(a => TurkceKarsilastirma.AdEsit(a, grup.Key));
            if (sablonAdi is null)
            {
                bildirimler.UyariEkle(sayfa, kaynak.BaslikSatirNo, grup.Key, "Şablonda olmayan sütun; içe aktarmada yok sayılır.");
                continue;
            }

            sutunlar.Add(sablonAdi, grup.Single().Indeks);
        }

        return tekrarVar ? null : sutunlar;
    }

    // Tanınan sütunlarının hepsi boş olan satır atlanır (yalnızca tanınmayan sütunda değeri olan satır da).
    private static List<AktarimSatiri> VeriSatirlari(AktarimSayfasi kaynak, IEnumerable<int> taninanIndeksler)
    {
        var indeksler = taninanIndeksler.ToList();
        return kaynak.Satirlar.Where(s => indeksler.Any(i => !s.Hucre(i).BosMu)).ToList();
    }
}
