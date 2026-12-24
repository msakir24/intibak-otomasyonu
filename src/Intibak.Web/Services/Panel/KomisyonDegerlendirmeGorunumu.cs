using System.Globalization;
using Intibak.Web.Domain;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services.Panel;

/// <summary>Komisyon ekranının görünür önerilerini deterministik kurallardan üretir; kararı kendisi uygulamaz.</summary>
public static class KomisyonDegerlendirmeGorunumu
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static BasvuruDegerlendirmeViewModel Olustur(MuafiyetBasvurusu basvuru,
        BasvuruAyrintisiViewModel ayrinti, string? bildirim, IReadOnlyList<string> hatalar)
    {
        var talepDersleri = DegerlendirmeVerisi.TalepEdilenDersler(basvuru.TalepTuru, basvuru.TranskriptDersleri);
        var kaynaklar = talepDersleri.Select(d => new KomisyonDersSecenegi(d.Id, d.Kod, d.Ad,
            Sayi(d.Kredi), d.Akts is { } akts ? Sayi(akts) : "—", null)).ToList();
        var mufredatDersleri = (basvuru.Mufredat?.Dersler ?? [])
            .OrderBy(d => d.Yariyil).ThenBy(d => d.Sira).ThenBy(d => d.Kod, StringComparer.Ordinal)
            .Select(d => new KomisyonDersSecenegi(d.Id, d.Kod, d.Ad, Sayi(d.Kredi), Sayi(d.Akts), d.Yariyil)).ToList();

        var eslestirmeler = basvuru.Eslestirmeler.OrderBy(e => e.Sira).ThenBy(e => e.Id).ToList();
        var satirlar = DegerlendirmeVerisi.Satirlar(eslestirmeler);
        var programAkts = basvuru.Mufredat?.ProgramAkts;
        var girdisi = programAkts is > 0 && basvuru.KayitSekli is { } kayitSekli
            ? new TamamlamaGirdisi(basvuru.Durum, talepDersleri.Select(DegerlendirmeVerisi.Kaynak).ToList(),
                satirlar, programAkts.Value, kayitSekli, null, null)
            : null;
        var sinirOnerisi = girdisi is null ? null : IntibakKurallari.YuzdeElliOnerisiUret(girdisi);
        var sinir = programAkts is > 0 && basvuru.KayitSekli is { } tur
            ? IntibakKurallari.MuafiyetSiniri(programAkts.Value, tur)
            : null;
        var oneriDurumlari = sinirOnerisi?.Satirlar.ToDictionary(s => s.SatirNo, s => s.Durum) ?? [];
        var kullanilanKaynaklar = eslestirmeler.SelectMany(e => e.Kaynaklar).Select(k => k.TranskriptDersiId).ToHashSet();
        var kullanilanHedefler = eslestirmeler.SelectMany(e => e.Hedefler).Select(h => h.DersId).ToHashSet();

        var eslestirmeGorunumleri = eslestirmeler.Select((e, sira) =>
        {
            var kendiKaynaklari = e.Kaynaklar.Select(k => k.TranskriptDersiId).ToHashSet();
            var kendiHedefleri = e.Hedefler.Select(h => h.DersId).ToHashSet();
            var satir = satirlar[sira];
            var oneri = oneriDurumlari.GetValueOrDefault(sira) switch
            {
                YuzdeElliDurumu.Kalir => "Sınır önerisi: Bu satır %50 sınırı içinde kalır.",
                YuzdeElliDurumu.MuafDegilOnerilir => "Sınır önerisi: “Muaf değil” değerlendirin.",
                YuzdeElliDurumu.KomisyonBelirler => "Sınır önerisi: Seçim komisyonun değerlendirmesine bağlı.",
                _ => null,
            };
            var uygunKaynaklar = kaynaklar.Where(k => !kullanilanKaynaklar.Contains(k.Id) || kendiKaynaklari.Contains(k.Id)).ToList();
            var uygunHedefler = mufredatDersleri.Where(h => !kullanilanHedefler.Contains(h.Id) || kendiHedefleri.Contains(h.Id)).ToList();
            return new KomisyonEslestirmeSatiriViewModel(
                e.Id,
                e.Sira,
                e.Kaynaklar.Select(k => k.TranskriptDersiId).Order().ToList(),
                e.Hedefler.Select(h => h.DersId).Order().ToList(),
                uygunKaynaklar,
                uygunHedefler,
                e.Karar,
                IntibakKurallari.NotOnerisi(satir) is { } not ? IntibakKurallari.KararAdi(not) : null,
                IntibakKurallari.Uyarilar(satir),
                oneri);
        }).ToList();

        return new BasvuruDegerlendirmeViewModel(
            ayrinti,
            Convert.ToBase64String(basvuru.SurumDamgasi ?? []),
            (basvuru.Durum is BasvuruDurumu.Yeni or BasvuruDurumu.Inceleniyor) && basvuru.MufredatId is not null,
            basvuru.Durum == BasvuruDurumu.KararHazir,
            basvuru.Mufredat?.Ad,
            programAkts,
            kaynaklar.Where(k => !kullanilanKaynaklar.Contains(k.Id)).ToList(),
            mufredatDersleri.Where(h => !kullanilanHedefler.Contains(h.Id)).ToList(),
            eslestirmeGorunumleri,
            IntibakKurallari.MuafAkts(satirlar),
            sinir,
            sinirOnerisi,
            basvuru.KomisyonNotu,
            basvuru.MuafAkts,
            basvuru.IntibakSinifi,
            basvuru.SinifElleGirildi,
            basvuru.IntibakYariyili,
            bildirim,
            hatalar);
    }

    private static string Sayi(decimal deger) => deger.ToString("0.##", Tr);
}
