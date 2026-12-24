# İntibak Otomasyonu

Daha önce başka bir programda ders almış öğrencilerin ders muafiyeti (intibak) başvurusunu baştan sona yürüten web uygulaması: öğrenci transkriptini
ve ders içeriklerini yükler, komisyon dersleri bölüm müfredatıyla eşleştirir, sistem kuralları denetler ve resmî yazıları hazırlar.

> **Bu bir bitirme projesidir.** Selçuk Üniversitesi Teknoloji Fakültesi'nin süreci örnek alınarak geliştirilmiştir;
> üniversitenin resmî sistemi değildir ve üniversitede kullanımda değildir. Ekranlardaki öğrenci, personel ve başvurular örnek veridir.

[![Tanıtım videosu (4 dk 44 sn, seslendirmeli)](docs/tanitim/bolum-paneli.jpg)](docs/tanitim/tanitim-videosu.mp4)

**[Tanıtım videosunu izle](docs/tanitim/tanitim-videosu.mp4)** (4 dk 44 sn, seslendirmeli)

## Kim ne yapar?

| Rol | Yaptıkları |
|---|---|
| **Öğrenci** | Dört adımda başvuru hazırlar, belgelerini yükler, transkriptten okunan dersleri onaylar, başvurusunun aşamasını izler |
| **Komisyon üyesi** | Başvuruyu ve belgeleri inceler, dersleri müfredatla eşleştirir (1:1, 1:2, N:1), muafiyet kararını ve notunu girer |
| **Komisyon başkanı** | Değerlendirmeyi tamamlar, sonuç belgelerini (PDF, Excel) ve üst yazıları hazırlar |
| **Bölüm başkanı** | Müfredatı Excel'den aktarır, denetler ve yürürlüğe alır |
| **Sistem yöneticisi** | Personel hesaplarını açar, kapatır ve rollerini belirler |

Komisyonun değerlendirmesi ara karardır; sonuç Fakülte Yönetim Kurulu kararıyla kesinleşir. Uygulama bu ayrımı her ekranda korur.

## Ekranlar

| Öğrenci ana sayfası | Müfredat |
|---|---|
| ![Öğrenci ana sayfası](docs/tanitim/ogrenci-ana-sayfa.jpg) | ![Müfredat](docs/tanitim/mufredat.jpg) |

| Başvuru ayrıntısı | Eşleştirmeler |
|---|---|
| ![Başvuru ayrıntısı](docs/tanitim/basvuru-ayrintisi.jpg) | ![Eşleştirmeler](docs/tanitim/eslestirmeler.jpg) |

| Yapay zekâ görüşü | Giriş |
|---|---|
| ![Yapay zekâ görüşü](docs/tanitim/ai-gorusu.jpg) | ![Giriş ekranı](docs/tanitim/giris.jpg) |

## Yapay zekâ nerede kullanılıyor, nerede kullanılmıyor?

- **Kullanılıyor:** Komisyon üyesi isterse, öğrencinin dersine anlamca en yakın bölüm derslerini sıralar ve ders içeriklerini
  konu konu karşılaştırır. Model (`bge-m3`, ONNX) uygulamayla aynı bilgisayarda çalışır; ders bilgisi dışarı gönderilmez.
- **Yalnızca önerir:** Eşleştirmeyi ve kararı her zaman komisyon verir. Model yoksa uygulama önerisiz çalışmaya devam eder.
- **Kullanılmıyor:** AKTS, not, süre ve %50 sınırı hesapları ile yüklenen belgelerin denetimi (ad soyad,
  belge türü) sabit kurallarla, kodla yapılır. Belge denetimi başvuruyu engellemez, uyarır.

## Teknolojiler

.NET 10 · ASP.NET Core MVC · Entity Framework Core 10 · SQL Server · ASP.NET Core Identity · ONNX Runtime ·
ClosedXML · PDFsharp-MigraDoc · PdfPig · xUnit v3 · kendi CSS'i ve az miktarda JavaScript (Bootstrap yok)

## Çalıştırma

Gerekenler: Windows, .NET 10 SDK, SQL Server Express.

```powershell
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:IntibakOtomasyonu" "Server=.\SQLEXPRESS;Database=IntibakOtomasyonu;Trusted_Connection=True;TrustServerCertificate=True" --project src/Intibak.Web
dotnet ef database update --project src/Intibak.Web --context IntibakDbContext
dotnet run --project src/Intibak.Web -- ilk-sistem-yoneticisi 90001 "Ad Soyad"
dotnet run --project src/Intibak.Web
```

Boş veritabanında müfredat ve hesap yoktur. Hesap açma, müfredat yükleme ve e-posta ayarları
[Kurulum Kılavuzu](docs/Kurulum-Kilavuzu.md)'nda anlatılır.

**Yapay zekâ modeli (isteğe bağlı):** Model büyük olduğu için (yaklaşık 2,3 GB) depoda yoktur. Gereken dosyalar ve
`YapayZeka:ModelKlasoru` ayarı [Kurulum Kılavuzu](docs/Kurulum-Kilavuzu.md)'nun 8. bölümündedir.

## Testler

```powershell
dotnet test
```

1952 test vardır; 1943'ü geçer, 9'u ayrı bir SQL Server test veritabanı tanımlanmadıysa atlanır.

## Bilinen sınırlar

- Öğrenci bilgi sistemine (ÖBİS) bağlı değildir; kurumun erişim bilgileri gerekir.
- Öğrenci kaydı ve şifre yenileme için e-posta sunucusu tanımlanmalıdır.
- Transkript okuma yalnızca metin içeren PDF'lerde çalışır, taranmış belgeyi okumaz; gerçek transkriptlerle ölçülmemiştir.
- Yaz okulu modülü varsayılan olarak kapalıdır; kurallarının bir bölümü kurum onayı bekleyen varsayımdır.
- Gerçek bir sunucuda yayımlanmamıştır.

## Belgeler

- [Kurulum Kılavuzu](docs/Kurulum-Kilavuzu.md)
- [Kullanım Kılavuzu](docs/Kullanim-Kilavuzu.md)
- [Yapay zekâ planı ve ölçümleri](docs/AS9-Yapay-Zeka-Plani.md)

Kod yorumlarında geçen "proje notları", "Yönerge Md." ve "AŞ" atıfları bu depoda bulunmayan geliştirme belgelerine aittir.

## Haklar

Selçuk Üniversitesi logosu ve yerleşke fotoğrafları ilgili hak sahiplerine aittir ve yalnızca projeyi tanıtmak için kullanılmıştır.
Yazı tipleri (IBM Plex Sans, Source Serif 4) SIL Open Font License ile dağıtılır.
