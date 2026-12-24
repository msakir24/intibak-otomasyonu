# AŞ9 planı — kurum içinde çalışan yapay zekâ

Tarih: 22.12.2026. Kullanıcı kararı: yapay zekâ açık olacak (K-09) ve **2. yol**: hazır açık modeller + kendi kodumuz;
belgeler kurum dışına çıkmaz. Uygulanan aşamalar: 9.1 (§6), 9.2 (§7), 9.3 ve 9.6'nın bir bölümü (§8).

## 1. Sınırlar

- Yapay zekâ **öneri** üretir, karar tablolarına yazamaz. Kredi, not, süre, taban puan ve sınır hesapları kuralla
  yapılır (P-Y Md. 28). Muafiyetteki %80 içerik şartı, model benzerlik oranıyla aynı şey sayılmaz.
- Çalışma sırasında dış servise istek yoktur; model dosyaları sunucuda durur (depoya konmaz).
- Üretken dil modeli (serbest metin yazan) bu planda **yoktur**. Gerekçeler eşleşen/eksik konulardan şablonla üretilir.
- Model çalışmazsa veya dosyası yoksa uygulama akışı bozulmaz; ekranda "hesaplanamadı" yazar.

## 2. Bileşenler (22.12.2026'da huggingface.co ve nuget.org'dan doğrulandı)

| İş | Aday | Lisans | Boyut / sürüm |
|---|---|---|---|
| Anlam benzerliği | `intfloat/multilingual-e5-small` (ONNX; Türkçe listede) | MIT | 470 MB; küçültülmüş 118 MB + 5 MB sözlük |
| Yedek aday (yalnızca e5 yetersiz kalırsa) | `BAAI/bge-m3` | MIT | yaklaşık 2,3 GB; Türkçe başarımı ayrıca ölçülmeli |
| Modeli çalıştırma | `Microsoft.ML.OnnxRuntime` | paket içi LICENSE dosyası (kurulumda okunacak) | 1.32.0 |
| Metni parçalara ayırma | `Microsoft.ML.Tokenizers` | MIT | 3.0.0 |
| PDF metni | `PdfPig` | Apache-2.0 | 0.1.16 |
| Taranmış sayfa: görüntüye çevirme | `PDFtoImage` | MIT | 6.1.0 |
| Taranmış sayfa: metin tanıma | `TesseractOCR` + `tur.traineddata` | Apache-2.0 (dil dosyasının lisansı indirirken kontrol edilecek) | 5.5.11 |

Geliştirme bilgisayarı: RTX 4050 ekran kartı, yaklaşık 7 GB bellek, 16 iş parçacığı. Anlam benzerliği ekran kartı
olmadan da çalışacak biçimde kurulacak. **Üretim sunucusunun donanımı bilinmiyor.**

## 3. Aşamalar (her biri ayrı onayla)

| Aşama | İçerik | Tamamlanma ölçütü | Migration |
|---|---|---|---|
| **9.1 Ölçüm** | Modeli indir; uydurma Türkçe ve İngilizce ders içeriği çiftleriyle dene | En az 30 ders çiftinde doğru karşılık ilk üçte; süre ve bellek ölçülmüş; model seçilmiş. Ölçüt tutmazsa durulur | Yok |
| **9.2 İçerik karşılaştırma** | Konu konu karşılanan / kısmen / eksik; yan yana gösterim; komisyon ekranında "öneri" etiketi | Testler + tarayıcı kontrolü; içeriği olmayan derste "karşılaştırılamaz" | Sonuç saklanmayacaksa yok |
| **9.3 Eşleştirme önerisi** | 1:1, 1:2, N:1 önerileri; AKTS ve not kuralları kodla; komisyon onaylamadan kayıt yok | Öneri karar alanına kendiliğinden yazılmıyor (yapı testi) | Yok |
| **9.4 Transkript okuma** | PDF metninden ders satırları; taranmışsa metin tanıma; emin olunmayan alan işaretli; öğrenci onaylar | Örnek biçimlerde alan alan doğruluk ölçülmüş | Gerekirse, ayrıca sorulur |
| **9.5 Belge kontrolü** | `KapaliBelgeKontrolu` yerine: belge türü, ad ve numara eşleşmesi, ders içeriği kapsamı | Yanlış türde belge uyarı alıyor; doğru belge engellenmiyor | Yok (alanlar var) |
| **9.6 Yardımcılar** | Başvuru özeti, şablon gerekçe, geçmiş kararlardan benzer örnek, gönderim öncesi uyarı | Komisyonun ara kararı öğrenciye görünmüyor | Gerekebilir |
| **9.7 Yönerge değişikliği** | Eski ve yeni maddeyi yan yana gösterme; onaysız kural değişmez | AŞ6 yönerge ekranına bağlı | Gerekebilir |

## 4. Bilinen sınırlar ve riskler

- İmza, kaşe ve noter onayının güvenilir tespiti bu yolda **vaat edilmez**; komisyon elle bakar.
- e5 modeli en fazla 512 parça okur; uzun içerikler konu konu bölünecek.
- Modelin sözlüğü ile .NET parçalayıcısının uyumu 9.1'de doğrulanacak (aynı girdide aynı çıktı).
- Uydurma örneklerle ölçüm gerçek başarıyı garanti etmez. Kimlik bilgileri silinmiş gerçek ders içerikleri ve
  transkript biçimi gerekirse kullanıcıdan istenir.

## 5. Sıra

Önerilen: 9.1 hemen (küçük ve riski erken gösterir), sonra AŞ7 ile birlikte 9.2 ve 9.3, ardından 9.4 – 9.7.

## 6. 9.1 ölçüm sonucu (22.12.2026)

Araç: ayrı bir ölçüm aracı (`AiOlcum`; bu depoda yoktur). Model dosyaları yerel bir klasördedir (`multilingual-e5-small`);
boyut ve SHA-256 değerleri huggingface.co kayıtlarıyla aynı. Veri **uydurmadır**: 22 hedef (prototipin doğrulanmamış
örnek içerikleri), 33 kaynak (16 Türkçe farklı ifade, 17 İngilizce); metinleri planı uygulayan yazdı.

| Yöntem (küçültülmüş model) | İlk sırada | İlk üçte |
|---|---|---|
| Bütün metin | 27/33 | 32/33 |
| Konu konu | 26/33 | 31/33 |
| Ortak kelime (karşılaştırma) | 19/33 | 25/33 |

- Tam model: bütün metin 27/33 ve 32/33. Küçültülmüş model doğrulukta geri kalmadı; ders başına 29 ms (tam: 55 ms),
  bellek artışı 134 MB (tam: 509 MB). **Seçim: küçültülmüş model.**
- İlk üçe giremeyen ders: İngilizce "Discrete mathematics" (3301258), 12. sırada.
- **Puanlar birbirine çok yakın:** konu konu puanında doğru çift ortancası 0,86, yanlış çift ortancası 0,83; en düşük
  doğru 0,838, en yüksek yanlış 0,882. Bu puan **yüzde olarak gösterilemez** ve tek eşikle "karşılandı / eksik" ayrımı
  yapılamaz. Model aday sıralamak için yeterli; 9.2'deki konu kapsamı için ayrıca ölçüm gerekir.
- Parçalayıcı: model kartındaki örnek sorgularda kimlik kaydırması 1 ile doğru ayrım (0,92 / 0,76), 0 ile ayrım yok.
  Hugging Face parçalayıcısıyla birebir çıktı karşılaştırması **yapılmadı**.
- Ölçüm yalnızca geliştirme bilgisayarında işlemciyle yapıldı.

### 6.1 `bge-m3` karşılaştırması (22.12.2026)

Aynı ders verisi ve ek olarak 30 "karşılıyor" + 30 "karşılamıyor" **uydurma** konu çifti (`AiOlcum/konular.json`;
olumsuzlar bilerek aynı alandan seçildi). İndirilen dosyaların boyutu ve SHA-256 değerleri kayıtlarla aynı.

| Ölçüm | e5-small (küçültülmüş) | bge-m3 |
|---|---|---|
| Ders, bütün metin: ilk sırada / ilk üçte | 27/33 · 32/33 | **32/33 · 33/33** |
| Konu çiftlerinde ayırt etme (AUC; 0,5 = rastgele) | 0,686 | 0,728 |
| Konu çiftlerinde en iyi eşikle doğruluk (eşik aynı veride seçildi; iyimser) | %70 | %72 |
| Ders başına süre (bu araçta, işlemciyle) | 38 ms | 478 ms |
| Bellek artışı | 181 MB | 1,2 GB |

- Ders sıralamasında **bge-m3 belirgin biçimde iyi.**
- **İki model de konu kapsamına karar veremiyor.** Bu puanlardan "karşılandı / eksik" hükmü veya örtüşme yüzdesi
  üretilmemelidir.

## 7. 9.2 uygulandı (22.12.2026)

Sayfa: `/Bolum/IcerikKarsilastirma/Index/{başvuruId}` (başvuru ayrıntısından bağlantı). Komisyon karşı dersin içeriğini
yapıştırır; en yakın 5 bölüm dersi ve seçilen dersin her konusunun yanında metindeki en yakın konu gösterilir. Puan,
yüzde ve hüküm yok; hiçbir şey kaydedilmez; migration yok.

- Testler: 1484 toplam, 1476 başarılı, 8 SQL testi atlandı.
- Tarayıcı: komisyon hesabı, açık ve koyu tema, 1440 ve 375 px genişlik; yatay taşma yok. 1920 px bakılmadı.
- ONNX Runtime resmî paketi varsayılan olarak Microsoft'a kullanım verisi gönderir (paketteki `Privacy.md`). Uygulamada
  ve ölçüm aracında model yüklenmeden kapatılır; Windows dışı sunucuda `ORT_DISABLE_TELEMETRY=1` de tanımlanmalı.
  Ağ trafiği ölçülmedi. 9.1 ve 9.1b ölçümleri telemetri açıkken çalıştı (yalnızca uydurma metin ve müfredat içeriği).
- Yayında `YapayZeka:ModelKlasoru` ayrıca verilmeli. İlk istek model yüklediği için yaklaşık bir dakika sürüyor.
- Gözlem: veritabanındaki 3301352 İşletim Sistemleri içeriği ağırlıkla önyükleme, disk ve dosya sistemi konularıdır;
  genel işletim sistemi konuları "İşletim Sistemleri Yönetimi"ne (3301666) daha yakın çıktı. Bölümle teyit edilmeli.

## 8. 9.3 ve 9.6'nın bir bölümü uygulandı (22.12.2026)

Sayfa: `/Bolum/Basvurular/Ayrinti/{başvuruId}`, komisyon değerlendirmesi bölümü. Migration, paket ve indirme yok.

**Eşleştirme önerisi** (POST `/Bolum/Basvurular/EslestirmeOner/{başvuruId}`, yalnızca komisyon, hiçbir şey kaydetmez):
- Komisyon bir transkript dersi (N:1 için birden çok) seçer, isterse içeriğini yapıştırır; en yakın 5 bölüm dersi sıralanır.
- Kural kontrolü ayrı sütundadır (`IntibakKurallari`: not, AKTS veya haftalık saat, %50 sınırı, kurala göre not) ve sırayı
  değiştirmez. AKTS'si yeten en çok 3 ikili 1:2 adayı olarak yazılır. Puan, yüzde ve içerik hükmü yoktur.
- "Formda seç" yalnızca yeni eşleştirme formunu doldurur; kaydı komisyon "Ekle" ile yapar.
- Yalnızca eşleştirilmemiş dersler önerilir. Model yoksa sayfa çalışır, "hesaplanamıyor" yazar.

**Başvuru özeti ve gerekçe taslağı** (model kullanılmaz, yalnızca kayıtlı alanlar ve kurallar): sayılar, "Kontrol edilecekler"
listesi ve verilmiş kararların dayanaklarından komisyon notu taslağı. Taslak kayıtlı notun sonuna eklenerek kutuya gelir;
komisyon düzenleyip kaydeder. Nedeni kayıtlardan çıkmayan "Muaf değil" kararına gerekçe uydurulmaz, listede belirtilir.

**Ölçüm — yalnızca ders adıyla sıralama** (48 uydurma karşı ders adı, `AiOlcum/adlar.js`; hedef: veritabanındaki 118
derslik müfredat, 114'ünün içeriği var; bge-m3):

| Yöntem | İlk sırada | İlk üçte | İlk beşte |
|---|---|---|---|
| Ad → ad, yazıldığı gibi (bölüm adları BÜYÜK HARF) | 26 | 32 | 35 |
| Ad → ad, baş harfi büyük yazım (`DersAdi`) | 33 | 39 | 40 |
| Ad → bölüm dersi içeriği | 25 | 36 | 40 |
| **İki sıranın birleşimi (kullanılan)** | 31 | **45** | **46** |

- İlk beşe giremeyenler: "Analiz I", "Digital Logic Design". Yöntem aynı veride seçildiği için sonuç iyimserdir; adlar
  uydurmadır. Birden çok dersin birlikte (N:1) sıralanması ölçülmedi.
- Müfredat gömmeleri bellekte ve model klasöründeki `mufredat-gommeleri-*.bin` dosyasında tutulur (metin değil, yalnızca
  özet ve vektör). Dosya yoksa ilk öneri bütün müfredatı hesaplar; yeniden başlatınca yalnızca karşı ders hesaplanır.
  Uygulamanın model klasörüne yazma izni yoksa önbellek yalnızca bellekte kalır.

**Yapılmayanlar:** 9.4 (transkript okuma) ve 9.5 (belge kontrolü) yeni paket ve dil dosyası ister. 9.6'dan geçmiş
kararlardan benzer örnek (yeterli gerçek karar yok) ve öğrenciye gönderim öncesi yapay zekâ uyarısı yapılmadı.

- Testler: 1828 toplam, 1819 başarılı, 9 SQL testi atlandı.
- Tarayıcı: gerçek model ve veritabanı, başvuru 12; 1440 px açık ve koyu tema, 375 px. 1920 px bakılmadı. Başvuruda
  verilmiş karar olmadığı için gerekçe taslağı tarayıcıda görülmedi, yalnızca testle doğrulandı.

## Ek — 22.12.2026

9.4 ve 9.5 metin içeren PDF için ilk sürüm olarak yazıldı (TranskriptOkuyucu, MetinBelgeKontrolu; model kullanmaz, kurallıdır). Kabul ölçütü olan gerçek örneklerle doğruluk ölçümü yapılmadı; taranmış belge için metin tanıma eklenmedi.
