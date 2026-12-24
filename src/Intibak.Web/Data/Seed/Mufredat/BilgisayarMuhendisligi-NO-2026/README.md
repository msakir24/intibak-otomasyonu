# Bilgisayar Mühendisliği Lisans (Normal Öğretim) müfredatı — veri dosyaları

Bu klasör, müfredat aktarım şablonunun (proje notları §10) CSV biçimidir: her sayfa ayrı bir dosyadır, ayraç noktalı
virgüldür, kodlama BOM'lu UTF-8'dir (Excel'de Türkçe karakterlerle açılır). Dosyalar `CsvOkuyucu.KlasorOku` ile okunur
ve `YapiDogrulayici` + `SatirDogrulayici`'dan geçer. Bu aşamada veritabanına **yazılmaz**.

## Kaynaklar

| Bilgi | Kaynak |
|---|---|
| Ders kodu, adı, yarıyıl, yerel kredi, AKTS, teorik ve uygulama saati, seçmeli havuzlar, seçilecek ders sayısı ve yuva kredi/AKTS | **Esas kaynak:** Selçuk Üniversitesi Teknoloji Fakültesi, *Bilgisayar Mühendisliği Bölümü Lisans Dersleri (Normal Öğretim)* PDF'i — Senato 24.07.2026 tarihli 07 sayılı toplantı, 2026-37 sayılı karar; belge tarihi 3.08.2026 |
| Öğretim dili (PDF'te yok) | Bologna: `https://bologna.selcuk.edu.tr/tr/dersler/teknoloji-bilgisayar_muhendisligi-bilgisayar_muhendisligi-lisans` (30.10.2026'da okundu) |
| Ortak zorunlu ayrımı (iki kaynakta da yok) | Kullanıcı kararı, 30.10.2026: Türk Dili 1–2, Atatürk İlkeleri ve İnkılap Tarihi 1–2, Yabancı Dil 1–2 |

## Kararlar ve notlar

- **Kodsuz seçmeli yuvalar** ("5. YARIYIL TEKNİK SEÇMELİ DERS" vb.) ders değildir; `Seçim Kuralları.csv`'de seçim sayısı
  ve yuva kredi/AKTS'si olarak tutulur. Havuz dersleri `Dersler.csv`'de *Seçmeli*, yarıyılları havuzun yarıyılıdır.
- **Ders adları PDF'teki gibidir.** Yalnızca "STAJ 1*" ve "STAJ 2*"deki yıldız (PDF dipnot işareti: stajların 40 iş günü
  olduğu ve 8. yarıyılda değerlendirildiği) addan çıkarılmıştır.
- **Sıra** PDF'teki sıradır (yarıyıl planı, ardından havuzlar).
- **`Dersler.csv`'de ders içeriği ve yaz okulu durumu boştur.** İçerikler ayrı tutulur (aşağıda); yaz okulu durumu
  kaynaklarda yoktur.
- **Kaynak farkları** `Kaynak Farkları.csv`'dedir; derste PDF'in değeri tutulur, Bologna'nın değeri silinmez:
  3301669 ders türü (PDF zorunlu / Bologna seçmeli), 3301754 ad ve AKTS (4 / 3), 3301776 AKTS (4 / 6) ve dokuz
  yazım/kısaltma farkı. Yalnızca harf büyüklüğü farkı (3301357 "iSTATİSTİK") fark sayılmaz.

## Ders içerikleri (`Icerik/Bologna İçerikleri.csv`)

Bologna'dan 30.10.2026 17:11 (UTC) itibarıyla alınmış içeriklerin **anlık görüntüsüdür**; içerik uydurulmaz ve eksik
kısımlar tamamlanmaz. Her satırda ders kodu, içerik durumu, kaynak adı ("Selçuk Üniversitesi Bologna Bilgi Paketi"),
dersin kalıcı Bologna adresi ("Ders Sayfasını Aç"), erişim zamanı ve içerik metni vardır. İçerik metni sayfada yazdığı
gibidir: dersin amacı, haftalık içerik (boş haftalar alınmaz) ve ders öğrenim çıktıları; haftalık kaynaklar alınmaz.

| Durum | Sayı | Dersler |
|---|---|---|
| Mevcut (15 haftanın hepsi dolu) | 112 | — |
| Eksik | 3 | 3301156 (14 hafta), 3301772 (13 hafta), 3301257 (15 haftanın 14'ünde yalnızca "-", birinde "Ara sınav") |
| Bulunamadı (amaç, hafta ve öğrenim çıktısı yok) | 3 | 3301669, 3301775, 3301776 |

Durum verinin kendisinden belirlenir: içerik yoksa "Bulunamadı"; boş ya da yalnızca "-" olmayan hafta sayısı 15'ten
azsa "Eksik"; değilse "Mevcut". (Önceki sürümdeki "3301651 13 hafta" bilgisi bir ayrıştırma hatasıydı: kaynak sütunundaki
sayılar hafta sanılmıştı; dersin 15 haftası da doludur.)

Aktarım: `dotnet run --project src/Intibak.Web -- mufredat-icerik-aktar "<bu klasörün tam yolu>" [--deneme | --geri-alma-denemesi]`.
Yalnızca içerik alanları yazılır; ders bilgileri ve kaynak farkları değişmez. İçeriği zaten aynı olan ders atlanır,
başka bir değerle girilmiş içerik üzerine yazılmaz.

## Doğrulanan toplamlar

Her yarıyıl 30 AKTS; toplam 240 AKTS ve 168 yerel kredi (PDF'teki toplamlarla aynı). 118 ders: 39 zorunlu, 6 ortak
zorunlu, 73 seçmeli (5 havuz: 13 + 18 + 15 + 19 + 8). Bunlar `tests/Intibak.Tests/Mufredat/MufredatVerisiTestleri.cs`
ile denetlenir.
