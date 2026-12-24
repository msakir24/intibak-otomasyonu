using Intibak.Web.Domain;
using Intibak.Web.ViewModels;

namespace Intibak.Web.Services;

/// <summary>Öğrencinin kendi başvurusundan, ara komisyon kararını göstermeyen ana sayfa özeti.</summary>
public static class OgrenciAnaSayfaVerisi
{
    public static AnaSayfaViewModel Olustur(MuafiyetBasvurusu? basvuru, GonderimGirdisi? taslakGirdisi = null)
    {
        if (basvuru is null)
        {
            return new AnaSayfaViewModel
            {
                Durum = AnaSayfaDurumu.BasvuruYok,
                Adimlar =
                [
                    new("Kayıt bilgileri", "Geldiğiniz üniversite, fakülte/program, kayıt şekli ve öğretim türü.", AdimDurumu.Bilgi),
                    new("Belgeler ve dersler", "Transkript ve ders içeriklerini yükleyin; okunan dersleri kontrol edin.", AdimDurumu.Bilgi),
                    new("Muafiyet talebi", "Uygun olan tüm derslerden ya da yalnızca seçtiğiniz derslerden.", AdimDurumu.Bilgi),
                    new("Kontrol ve gönder", "Dilekçeniz bilgilerinizle doldurulur; onaylayıp gönderirsiniz.", AdimDurumu.Bilgi),
                ],
                Duyurular = []
            };
        }

        if (basvuru.Durum == BasvuruDurumu.Taslak)
        {
            var ilkTamam = taslakGirdisi?.ProfilVar == true && taslakGirdisi.KayitBilgileriTamam;
            var ikinciTamam = taslakGirdisi is { } g
                && g.Belgeler.Any(b => b.Tur == BelgeTuru.Transkript)
                && g.Belgeler.All(b => b.Kontrol != BelgeKontrolDurumu.Gecmedi)
                && g.Dersler.Count > 0
                && g.Dersler.All(d => DersKurallari.AktsVeyaSaatVar(d.Akts, d.HaftalikSaat));
            var ucuncuTamam = taslakGirdisi is { } talep
                && talep.TalepTuru is not null
                && GonderimKontrolu.TalepEdilenDersler(talep.TalepTuru, talep.Dersler).Count > 0
                && (talep.TalepTuru != MuafiyetTalebiTuru.SecilenDersler
                    || !string.IsNullOrWhiteSpace(talep.TalepGerekcesi));

            return new AnaSayfaViewModel
            {
                Durum = AnaSayfaDurumu.Taslak,
                Basvuru = new(basvuru.BasvuruNo, "Gönderimde atanacak", "Son kayıt",
                    TurkiyeZamani.Gun(basvuru.GuncellenmeZamani)),
                Adimlar =
                [
                    new("Kayıt bilgileri", "Geldiğiniz üniversite, program ve kayıt şekli.", ilkTamam ? AdimDurumu.Tamamlandi : AdimDurumu.Simdiki),
                    new("Belgeler ve dersler", "Transkript ve ders içeriklerini yükleyin, okunan dersleri kontrol edin.", !ilkTamam ? AdimDurumu.Bekliyor : ikinciTamam ? AdimDurumu.Tamamlandi : AdimDurumu.Simdiki),
                    new("Muafiyet talebi", "Tüm uygun dersler ya da seçtiğiniz dersler.", !ilkTamam || !ikinciTamam ? AdimDurumu.Bekliyor : ucuncuTamam ? AdimDurumu.Tamamlandi : AdimDurumu.Simdiki),
                    new("Kontrol ve gönder", "Dilekçe önizlemesi ve onay.", ilkTamam && ikinciTamam && ucuncuTamam ? AdimDurumu.Simdiki : AdimDurumu.Bekliyor),
                ],
                Duyurular = []
            };
        }

        return new AnaSayfaViewModel
        {
            Durum = AnaSayfaDurumu.Gonderildi,
            Basvuru = new(basvuru.BasvuruNo,
                basvuru.Donem is { } donem ? BasvuruKurallari.DonemAdi(donem.AkademikYil, donem.Tur) : "Dönem bilgisi yok",
                basvuru.GonderilmeZamani is null ? "Oluşturulma" : "Gönderim",
                TurkiyeZamani.Gun(basvuru.GonderilmeZamani ?? basvuru.OlusturulmaZamani)),
            Adimlar =
            [
                new("Başvuru alındı", "Başvurunuz kaydedildi.", AdimDurumu.Tamamlandi),
                new("Komisyon değerlendirmesi", "Komisyon derslerinizi bölüm dersleriyle eşleştirir.", AdimDurumu.Simdiki),
                new("Fakülte Yönetim Kurulu kararı", "Sonuç kurul kararıyla kesinleşir.", AdimDurumu.Bekliyor),
                new("Sonuç bildirimi", "Sonuç size bildirildiğinde itiraz süresi başlar.", AdimDurumu.Bekliyor),
            ],
            Duyurular = []
        };
    }
}
