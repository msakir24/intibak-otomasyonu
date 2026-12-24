using Intibak.Web.Domain;

namespace Intibak.Web.Services.MufredatAktarimi;

/// <summary>
/// Doğrulanmış müfredatı (<see cref="AktarilacakMufredat"/>) kaydedilecek varlık ağacına çevirir. Veritabanına bağlı
/// değildir; testler ağacı doğrudan inceler. Müfredat her zaman yeni ve geçersiz (<c>Gecerli = false</c>) oluşur
/// (Md. 27: etkinleştirme ayrı bir işlemdir). Bağlantılar kodla kurulur; kodlar Türkçe kurallarla büyük/küçük harfe
/// duyarsız eşleşir (doğrulama aynı kuralla yapıldığı için her kod tek bir kayda karşılık gelir).
/// </summary>
public static class MufredatEslestirici
{
    /// <summary>Dosyada içerik varsa içeriğin kaynağı olarak yazılır (dosyanın kendisi kaynaktır).</summary>
    public const string DosyaIcerikKaynagi = "Müfredat aktarım dosyası";

    public static Mufredat Varliklar(AktarilacakMufredat m, DateTime simdiUtc)
    {
        ArgumentNullException.ThrowIfNull(m);

        var mufredat = new Mufredat { Ad = m.Ad, Gecerli = false, OlusturulmaZamani = simdiUtc };

        var dersler = new Dictionary<string, Ders>(TurkceKarsilastirma.Karsilastirici);
        foreach (var d in m.Dersler)
        {
            var icerikVar = !string.IsNullOrWhiteSpace(d.Icerik);
            var ders = new Ders
            {
                Mufredat = mufredat,
                Kod = d.Kod,
                Ad = d.Ad,
                Yariyil = d.Yariyil,
                Kredi = d.Kredi, // yerel kredi
                Akts = d.Akts,   // AKTS; ayrı alan, birbirinden türetilmez
                OgretimDiliId = d.OgretimDiliId,
                Tur = d.Tur,
                Sira = d.Sira,
                TeorikSaat = d.TeorikSaat,
                UygulamaSaat = d.UygulamaSaat,
                // İçerik yalnızca dosyada varsa ve dosya kaynağıyla yazılır; yoksa "alınmadı" kalır (uydurulmaz).
                Icerik = icerikVar ? d.Icerik : null,
                IcerikDurumu = icerikVar ? IcerikDurumu.Mevcut : IcerikDurumu.Alinmadi,
                IcerikKaynagi = icerikVar ? $"{DosyaIcerikKaynagi}: {m.Ad}" : null,
                IcerikKaynakAdi = icerikVar ? DosyaIcerikKaynagi : null,
                IcerikAlinmaZamani = icerikVar ? simdiUtc : null,
            };
            if (d.YazOkulu is { } durum && m.YazOkuluYili is { } yil)
            {
                ders.YazOkuluDurumlari.Add(new DersYazOkuluDurumu { Ders = ders, Yil = yil, Durum = durum });
            }
            mufredat.Dersler.Add(ders);
            dersler.Add(d.Kod, ders);
        }

        var havuzlar = new Dictionary<string, SecmeliHavuz>(TurkceKarsilastirma.Karsilastirici);
        foreach (var h in m.Havuzlar)
        {
            var havuz = new SecmeliHavuz { Mufredat = mufredat, Kod = h.Kod, Ad = h.Ad, HavuzTuruId = h.HavuzTuruId };
            mufredat.SecmeliHavuzlar.Add(havuz);
            havuzlar.Add(h.Kod, havuz);
        }

        foreach (var k in m.SecimKurallari)
        {
            havuzlar[k.HavuzKodu].SecimKurallari.Add(new HavuzSecimKurali
            {
                SecmeliHavuz = havuzlar[k.HavuzKodu],
                Yariyil = k.Yariyil,
                SecimSayisi = k.SecimSayisi,
                YuvaKredisi = k.YuvaKredisi,
                YuvaAkts = k.YuvaAkts,
                Sira = k.Sira,
            });
        }

        foreach (var b in m.HavuzDersleri)
        {
            var baglanti = new HavuzDersi { SecmeliHavuz = havuzlar[b.HavuzKodu], Ders = dersler[b.DersKodu] };
            havuzlar[b.HavuzKodu].HavuzDersleri.Add(baglanti);
            dersler[b.DersKodu].HavuzDersleri.Add(baglanti);
        }

        foreach (var f in m.KaynakFarklari)
        {
            dersler[f.DersKodu].KaynakFarklari.Add(new DersKaynakFarki
            {
                Ders = dersler[f.DersKodu],
                Alan = f.Alan,
                EsasKaynak = f.EsasKaynak,
                EsasDeger = f.EsasDeger,
                KarsiKaynak = f.KarsiKaynak,
                KarsiDeger = f.KarsiDeger,
                Aciklama = f.Aciklama,
                TespitZamani = simdiUtc,
            });
        }

        return mufredat;
    }
}
