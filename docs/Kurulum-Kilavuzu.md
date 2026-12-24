# İntibak Otomasyonu — Kurulum Kılavuzu (TASLAK)

Tarih: 22.12.2026. Durum: **taslak**. Yalnızca bu depodaki kod, yapılandırma dosyaları ve komutlara bakılarak yazıldı; kurumun
gerçek sunucusunda uçtan uca denenmedi. Bu belgede gerçek parola, bağlantı dizesi veya anahtar yoktur; `<...>` ile gösterilen
her değer kurum tarafından belirlenecek yer tutucudur. Yönerge Md. 32 "kurulum dokümanı" teslim kaleminin ilk sürümüdür.

## 1. Gereksinimler

| Bileşen | Sürüm / not |
|---|---|
| .NET SDK | 10.0 (geliştirme için SDK; yalnızca çalıştırmak için ASP.NET Core 10 çalışma zamanı yeter). Geliştirme bilgisayarında SDK 10.0.403 ve çalışma zamanı 10.0.14 kurulu; NuGet paketleri ve `dotnet-ef` 10.0.16 |
| Veritabanı | SQL Server 2022 Express (örnek `.\SQLEXPRESS`), sunucu harmanlaması `Turkish_CI_AS`, Windows kimlik doğrulaması |
| İşletim sistemi | Windows (depodaki betikler ve bağlantı biçimi Windows kimlik doğrulaması içindir) |
| E-posta | Öğrenci kaydı ve şifre yenileme için SMTP sunucusu (isteğe bağlı; yoksa bu iki özellik kapalı kalır, bkz. §5) |

Kaynak koddan çalışmak için ayrıca `dotnet-ef` aracı gerekir; proje içi araç olarak sabitlenmiştir:

```bash
dotnet tool restore
```

## 2. Kaynak koddan derleme ve test

```bash
dotnet build
dotnet test
```

Testlerin çoğu veritabanına bağlanmaz. SQL Server gerektiren testler `INTIBAK_SQL_TEST_CONNECTION` ortam değişkeni tanımlı
değilse atlanır. Bu değişken, **yalnızca** bu amaçla ayrılmış bir test veritabanını
göstermelidir; canlı veritabanına yöneltilmemelidir.

## 3. Veritabanı

1. SQL Server Express'te bir örnek hazırlayın (örn. `.\SQLEXPRESS`). Uygulama `IntibakOtomasyonu` adlı veritabanını kullanır;
   bu örnekteki başka veritabanlarına dokunulmaz.
2. Bağlantı dizesini **user-secrets** ile verin. Değer depoya, koda ve terminal çıktısına yazılmaz. Anahtar:
   `ConnectionStrings:IntibakOtomasyonu`. Gizli bilgi içermeyen biçim (Windows kimlik doğrulaması):

   ```
   Server=<sunucu>\<örnek>;Database=IntibakOtomasyonu;Trusted_Connection=True;TrustServerCertificate=True
   ```

   ```bash
   dotnet user-secrets set "ConnectionStrings:IntibakOtomasyonu" "<yukarıdaki biçimde bağlantı dizesi>" --project src/Intibak.Web
   ```

   Anahtar yoksa veya boşsa uygulama açılışta anlaşılır bir hatayla durur (değer hata iletisine yazılmaz).
   User-secrets yalnızca Development ortamında yüklenir; **Production'da** bağlantı dizesi ortam değişkeniyle verilir:
   `ConnectionStrings__IntibakOtomasyonu`.
3. Şemayı migration'larla oluşturun (veritabanı yoksa EF `Turkish_CI_AS` harmanlamasıyla kendisi oluşturur):

   ```bash
   dotnet ef database update --project src/Intibak.Web --context IntibakDbContext
   ```

   Depoda 24 migration vardır; hepsi uygulandığında şema 37 tablo olur (7 Identity + 30 uygulama tablosu; kaynak:
   `Data/Migrations/IntibakDbContextModelSnapshot.cs`). `database update` hedef belirtilmeden çalıştırılırsa bekleyen
   bütün migration'ları, yaz okulununkini de uygular.
   Roller (Ogrenci, KomisyonUyesi, KomisyonBaskani, BolumBaskani, SistemYoneticisi) migration ile tohumlanır.
   **Uyarı:** `database update` ve diğer migration komutlarını yalnızca kurulum yaptığınız veritabanına yöneltin;
   içinde veri olan veritabanında önce yedek alın (§7.1).

## 4. İlk hesaplar

Herkese açık bir personel kaydı veya rol atayan web uç noktası **yoktur**. Personel hesapları şu iki yoldan açılır:

### 4.1 Komut satırı (sunucuda, veritabanına erişimi olan yetkili kişi)

```bash
dotnet run --project src/Intibak.Web -- personel-hesap ekle <personel no> "<ad soyad>" <rol>
dotnet run --project src/Intibak.Web -- personel-hesap rol <personel no> <rol>
```

Atanabilir roller: `KomisyonUyesi`, `KomisyonBaskani`, `BolumBaskani`. Parola komut satırında verilmez; komut iki kez, yıldızla
gizleyerek sorar. Komisyonun tek başkanı olur: yeni başkan atandığında önceki başkan komisyon üyesi olur.

### 4.2 İlk sistem yöneticisi

`SistemYoneticisi` rolü yalnızca "Yönetim" alanına (`/Yonetim`, personel hesapları ekranı) girebilir. Bu rolü ne
`personel-hesap` komutu ne de yönetim ekranı atayabilir; temiz kurulumda ilk yönetici hesabı yalnızca şu **tek seferlik
komutla** açılır (web uç noktası yoktur; veritabanına erişimi olan yetkili kişi sunucuda çalıştırır):

```bash
dotnet run --project src/Intibak.Web -- ilk-sistem-yoneticisi <kullanıcı no> "<ad soyad>"
```

- **Parola komut satırında verilmez** (kabuk geçmişine düşmesin diye): komut iki kez, yıldızla gizleyerek sorar. Parola
  kuralı Identity ile aynıdır (en az 10 karakter; büyük harf, küçük harf, rakam ve harf/rakam dışı bir karakter; en fazla
  128). Parola ekrana, günlüğe veya denetim kaydına yazılmaz. Parola üçüncü bir argüman olarak yazılırsa komut çalışmaz
  (kullanım hatası) ve yazılanı ekrana basmaz.
- **Yalnızca sistemde hiç sistem yöneticisi yokken çalışır.** Bir tane bile varsa komut parola bile sormadan reddeder; bu
  yoldan ikinci bir yönetici oluşturulamaz. Kontrol ve hesap oluşturma tek Serializable veritabanı işlemindedir; iki komut
  aynı anda çalıştırılsa da en fazla biri başarılı olur.
- Yalnızca `SistemYoneticisi` rolü verilir, başka rol verilmez. Aynı numarayla bir hesap zaten varsa o hesap yükseltilmez;
  komut reddedilir. Hesap oluşturma, denetim kaydına mevcut `PersonelHesabiOlusturuldu` türüyle ve konsol aktörüyle yazılır.
- Çıkış kodu: 0 başarılı, 1 doğrulama/işlem hatası veya yönetici zaten var, 2 kullanım hatası.

İlk yönetici girişten sonra `/Yonetim` ekranına yönlenir; komisyon üyesi, komisyon başkanı ve bölüm başkanı hesaplarını oradan
(ya da §4.1'deki komutla) açar.

### 4.3 Öğrenci hesapları

Öğrenci hesabı, yalnızca **kayda uygun öğrenci listesinde** bulunan ve **kurumsal e-posta adresini doğrulayan** öğrenciye açılır:

1. Yetkili kişi, UTF-8 CSV dosyasını (başlık satırı tam olarak `OgrenciNo;AdSoyad;Eposta`; öğrenci numarası 5–12 rakam; e-posta,
   yapılandırılan kurum alan adına ait) komutla yükler:

   ```bash
   dotnet run --project src/Intibak.Web -- ogrenci-listesi <dosya.csv> --onizle
   dotnet run --project src/Intibak.Web -- ogrenci-listesi <dosya.csv> --uygula
   ```

   Önce `--onizle` ile veritabanına yazmadan sonuç görülür.
2. Öğrenci giriş sayfasındaki öğrenci kayıt bağlantısından e-posta adresini girer; adres listedeyse doğrulama bağlantısı
   gönderilir (bağlantı 1 saat geçerlidir ve tek kullanımlıktır), öğrenci bağlantıdan parolasını belirler. Adres listede yoksa
   da ekranda aynı yanıt gösterilir (listede olup olmadığı açığa çıkmaz).
3. Bu akış için §5'teki SMTP ve `Hesap:*` ayarları gerekir.

## 5. Yapılandırma

Ayarlar `appsettings.json` üzerine `appsettings.<Ortam>.json`, user-secrets (yalnızca Development) ve ortam değişkenleri ile
biner. İç içe anahtarlar ortam değişkeninde `__` ile yazılır (ör. `Hesap__Smtp__Sunucu`). Sırlar dosyalara yazılmaz.

| Anahtar | Amaç | Not |
|---|---|---|
| `ConnectionStrings:IntibakOtomasyonu` | Veritabanı | Zorunlu; bkz. §3 |
| `Hesap:GenelAdres` | Doğrulama/şifre yenileme bağlantılarının kökü | **https** olmalı; yoksa öğrenci kaydı ve şifre yenileme kapalı kalır |
| `Hesap:OgrenciEpostaAlanAdi` | Öğrenci kurum e-posta alan adı | Öğrenci listesi doğrulaması ve kayıt için gerekir |
| `Hesap:Smtp:Sunucu`, `Port`, `Gonderen`, `KullaniciAdi`, `Parola` | E-posta gönderimi | Kimlik bilgileri yalnızca ortam değişkeni veya gizli depo ile verilir |
| `Belgeler:Klasor` | Yüklenen PDF belgelerin klasörü | Web kökü dışında, şifreli ve yedekli bir birim olmalı. Verilmezse varsayılan olarak kullanıcı profili klasörüne yazılır; **üretim için uygun değildir** |
| `IsGunuTakvimi` | Komisyon süresi için resmî tatil günleri | `appsettings.json` içinde 2024–2027 yıllık tatiller var; yeni yıllar için güncellenmelidir |
| `YazOkulu:Etkin` | Yaz okulu modülünü açar | Varsayılan `false`. Migration uygulanmadan `true` yapılmaz; bkz. §7 |
| `YazOkulu:BolumProgramKodu:Yks`, `:Dgs` | Bölümün kendi ÖSYM program kodu | Tanımsızsa öğrencinin taban puanı bulunmaz, kontrol "kontrol edilemedi" olur; bkz. §7 |
| `YapayZeka:ModelKlasoru` | Yerel anlam benzerliği modelinin klasörü | Boşsa uygulama çalışır, karşılaştırma ve öneri hesaplanmaz; bkz. §8 |
| `BelgeKontrolu:Etkin` | Yapay zekâ belge kontrolü | `false`; kodda yalnızca "kapalı" gerçekleme vardır (`KapaliBelgeKontrolu`), `true` yapmak bir kontrol eklemez |

### E-posta ve gönderim kuyruğu

- SMTP ayarı `Hesap:Smtp` altındadır: `Sunucu`, `Port` (varsayılan 587), `Gonderen`, `KullaniciAdi`, `Parola`. Bağlantı her
  zaman TLS ile kurulur. Kullanıcı adı ve parola ya birlikte verilir ya da ikisi de boş bırakılır.
- **Hesap e-postaları** (öğrenci kaydı, şifre yenileme) istekten ayrı, bellekteki bir kuyrukla arka planda gönderilir:
  aynı adrese aynı türde ileti 2 dakika dolmadan yeniden kuyruğa girmez; kuyruk en fazla 200 ileti tutar, doluysa yeni
  ileti gönderilmez (günlüğe uyarı yazılır). **Uygulama yeniden başlarsa bekleyen iletiler düşer**; kullanıcı yeniden
  ister. Gönderim hatası kullanıcıya gösterilmez, yalnızca günlüğe hata türü yazılır; kurulumdan sonra bir deneme
  iletisiyle SMTP'yi doğrulayın.
- **Yaz okulu sonuç e-postaları** bu kuyruğu kullanmaz: sonuç yayınlanırken istek içinde tek tek gönderilir, her
  başvurunun sonucu kaydedilir ve gitmeyenler panelden yeniden gönderilebilir. Aynı döneme eşzamanlı gönderimi
  engelleyen kilit uygulama belleğindedir; tek uygulama örneği varsayılır.

### Production ortamı (`ASPNETCORE_ENVIRONMENT=Production`)

`appsettings.Production.json` örnek yapılandırmadır ve yer tutucu değerler içerir (`AllowedHosts`, `DataProtection:AnahtarKlasoru`,
`ForwardedHeaders`, `Hsts`). **Yer tutucu veya eksik değer varsa uygulama Production'da açılmaz.** Dağıtımdan önce:

- `AllowedHosts`: gerçek alan adı (`*` kabul edilmez).
- `DataProtection:AnahtarKlasoru`: yalnızca uygulama hesabının okuyup yazabildiği, yedeğe dahil, mutlak klasör yolu. Oturum
  çerezleri, anti-forgery, şifre yenileme ve kayıt bağlantıları bu anahtarlara bağlıdır.
- Ters vekil arkasındaysa `ForwardedHeaders:KnownProxies/KnownNetworks`; boşsa `X-Forwarded-*` başlıklarına güvenilmez.
  Dağıtımdan sonra doğrulanır: hız sınırı istemci adresine göre çalışıyor mu (tanımsızsa bütün kullanıcılar vekilin tek
  adresini paylaşır) ve HTTPS yönlendirme döngüye girmiyor mu.
- `Hsts:MaxAgeGun`: TLS ve alan adı doğrulandıktan sonra kademeli artırılır (7, 30, 365).
- Sırlar (bağlantı dizesi, SMTP parolası) ortam değişkeni veya sunucudaki gizli depo ile verilir.

### ÖBİS (öğrenci bilgi sistemi) — **henüz yapılandırması yok**

Öğrenci bilgi sisteminden GANO ve kayıt bilgisi alan bir arayüz (`IOgrenciBilgiKaynagi`) tanımlıdır, ancak bu belgenin
yazıldığı tarihte uygulamada yalnızca "kapalı" bir gerçekleme vardır (`KapaliOgrenciBilgiKaynagi`): gerçek bir ÖBİS bağlantısı,
adresi, kimlik bilgisi veya yapılandırma anahtarı **yoktur**. Entegrasyon kuruma özgü erişim bilgileri ve sözleşme
alındığında yapılacaktır; bu nedenle burada ayar adı veya örnek bağlantı uydurulmamıştır. ÖBİS bağlanana kadar GANO gibi
bilgiler gerçek veriyle gösterilmez.

## 6. Müfredat verisi

Müfredat iki yoldan yüklenir. **Web:** bölüm başkanı "Müfredat" ekranındaki "Excel'den içe aktar" bağlantısıyla `.xlsx`
şablonunu indirir, doldurur, denetletir ve onaylayarak kaydeder (dosya en fazla 5 MB; ayrıntı `docs/Kullanim-Kilavuzu.md`).
**Komut satırı:** CSV klasöründen yüklenir. Depoda Bilgisayar Mühendisliği (Normal Öğretim) müfredatının CSV dosyaları ve
kaynak notları `src/Intibak.Web/Data/Seed/Mufredat/BilgisayarMuhendisligi-NO-2026/` altındadır (gerçek bölüm kaynağına göre
hazırlanmış; ayrıntı için oradaki `README.md`).

```bash
# 1) Önce doğrulama (veritabanına yazmaz)
dotnet run --project src/Intibak.Web -- mufredat-aktar <müfredat klasörü> --deneme
# 2) Kaydet (tek işlemde; hata varsa hiçbir şey yazılmaz; yeni müfredat "geçerli değil" olarak oluşur)
dotnet run --project src/Intibak.Web -- mufredat-aktar <müfredat klasörü>
# 3) Ders içerikleri (isteğe bağlı; yalnızca içerik alanlarını yazar)
dotnet run --project src/Intibak.Web -- mufredat-icerik-aktar <müfredat klasörü> --deneme
```

Yeni müfredat kendiliğinden geçerli olmaz. Etkinleştirme açık bir işlemdir; iki yol vardır: komut satırı
(`mufredat-etkinlestir <müfredat kimliği> <program AKTS>`, AKTS nokta ile yazılır) ve bölüm başkanının kullandığı
"Müfredat" ekranındaki etkinleştirme düğmesi. Geçerli müfredat yokken öğrenci başvuruları **gönderilemez**
(taslak korunur).

## 7. Yaz okulu modülü (varsayılan kapalı)

`YazOkulu:Etkin` kapalıyken yaz okulu sayfaları 404 döner, panel menüsünde yaz okulu görünmez ve modülden veritabanına
sorgu gitmez; yalnızca öğrenci menüsündeki "Yaz okulu başvurusu" bağlantısı kalır ve bir "hazırlanıyor" sayfası açar.
**Açmadan önce:** yaz okulu kurallarındaki varsayımlar (kodda `Y-*` olarak işaretli) geçicidir ve onay bekler; sonuç listesi biçimi için
KVKK/kurum onayı gerekir. Aşağıdaki adımlar bu belge için çalıştırılmadı.

### 7.1 Önce yedek

Veritabanı yedeğini alın ve doğrulayın (klasör SQL Server'ın çalıştığı makinededir; SQL Server hizmet hesabının yazma
izni olmalı):

```bash
sqlcmd -S ".\SQLEXPRESS" -E -b -Q "BACKUP DATABASE [IntibakOtomasyonu] TO DISK = N'<yedek klasörü>\IntibakOtomasyonu_yazokulu_oncesi.bak' WITH COPY_ONLY, CHECKSUM"
sqlcmd -S ".\SQLEXPRESS" -E -b -Q "RESTORE VERIFYONLY FROM DISK = N'<yedek klasörü>\IntibakOtomasyonu_yazokulu_oncesi.bak' WITH CHECKSUM"
```

Yüklenen belgeler veritabanında değil diskte durur (`Belgeler:Klasor`); o klasörü de ayrıca yedekleyin.

### 7.2 Migration'ı uygulama

Uygulamayı durdurun; bağlantı dizesinin hedef veritabanını gösterdiğinden emin olun.

```bash
dotnet tool restore
dotnet ef migrations list --project src/Intibak.Web --context IntibakDbContext
dotnet ef database update 20261222021053_YazOkulu --project src/Intibak.Web --context IntibakDbContext
```

`migrations list` bekleyenleri "(Pending)" diye gösterir. Migration 7 tablo ekler ve işlem kaydı türlerine ait CHECK
kısıtını genişletir. SQL'i önceden incelemek isterseniz:

```bash
dotnet ef migrations script 20261220162925_PersonelHesabiKapatmaAcma 20261222021053_YazOkulu --idempotent --project src/Intibak.Web --context IntibakDbContext --output yazokulu.sql
```

Geri dönüş için yedekten geri yükleyin. Geri alma migration'ı yaz okulu tablolarını ve içindeki veriyi siler; yeni
işlem kaydı türleriyle yazılmış kayıt varsa eski CHECK kısıtına dönüş başarısız olabilir (denenmedi).

### 7.3 Açma ve program kodu

```
YazOkulu:Etkin = true                      (ortam değişkeni: YazOkulu__Etkin)
YazOkulu:BolumProgramKodu:Yks = <ÖSYM kodu> (ortam değişkeni: YazOkulu__BolumProgramKodu__Yks)
YazOkulu:BolumProgramKodu:Dgs = <ÖSYM kodu> (ortam değişkeni: YazOkulu__BolumProgramKodu__Dgs)
```

Ayar değişince uygulama yeniden başlatılır. Program kodunun resmî değeri projede **bilinmiyor**; tahmin yazmayın.
Ardından:

1. Komisyon üyesi veya başkanı "Yaz okulu → Taban puanlar" sayfasından yıl ve sınav (YKS/DGS) seçip CSV yükler
   (UTF-8, ayraç `;`, sütunlar: `Program kodu`, `Üniversite`, `Üniversite türü`, `Fakülte / Yüksekokul`, `Program`,
   `Puan türü`, `Öğretim türü`, `Burs durumu`, `En küçük puan`). Bu şablon projeye aittir; ÖSYM'nin dosya biçimi
   doğrulanmadı.
2. "Açılan dersler" sayfasından o yılın açılan/açılmayan derslerini girer.
3. Komisyon başkanı dönemi başvuruya açar.

## 8. Yapay zekâ modeli (isteğe bağlı)

İçerik karşılaştırma ve ders eşleştirme önerisi, sunucuda çalışan `BAAI/bge-m3` (ONNX, MIT lisanslı) modelini kullanır.
Model **depoda değildir** ve uygulama onu indirmez; dosyaları kurum, huggingface.co/BAAI/bge-m3 deposunun `onnx`
klasöründen alır ve bir klasöre koyar. Geliştirme bilgisayarındaki klasörde şu dosyalar vardır:

| Dosya | Yaklaşık boyut |
|---|---|
| `model.onnx` | 0,7 MB |
| `model.onnx_data` (ağırlıklar) | 2,3 GB |
| `Constant_7_attr__value` | 64 KB |
| `sentencepiece.bpe.model` | 5 MB |

Uygulama `model.onnx` ve `sentencepiece.bpe.model` dosyalarını arar; `model.onnx` ağırlıkları yanındaki `model.onnx_data`
dosyasından okur. Dosyaların hepsini birlikte kopyalayın ve boyut/özet değerlerini kaynak sayfayla karşılaştırın.

```
YapayZeka:ModelKlasoru = <model klasörü>   (ortam değişkeni: YapayZeka__ModelKlasoru)
ORT_DISABLE_TELEMETRY = 1                  (sunucu ortam değişkeni)
```

- ONNX Runtime'ın resmî paketi varsayılan olarak Microsoft'a kullanım verisi gönderir. Uygulama model yüklenmeden önce
  telemetriyi kapatır; yine de sunucuda `ORT_DISABLE_TELEMETRY=1` tanımlayın (özellikle Windows dışında). Ağ trafiği
  ölçülmedi.
- Model ilk kullanımda yüklenir; ilk istek yaklaşık bir dakika sürebilir. Geliştirme bilgisayarındaki ölçümde bellek
  artışı yaklaşık 1,2 GB idi. Üretim sunucusunun donanımı bilinmiyor; bellek yeterliliğini kurulumda deneyin.
- Yükleme bir kez denenir. Dosya eksik veya bozuksa uygulama çalışmaya devam eder, ekranda "hesaplanamıyor" yazar;
  dosyayı düzelttikten sonra uygulamayı yeniden başlatın.
- Belge metni dış bir servise gönderilmez.

## 9. Çalıştırma

```bash
dotnet run --project src/Intibak.Web
```

Geliştirme için yerel adres uygulama açılırken konsola yazılır. Üretimde uygulama
IIS/ters vekil arkasında yayımlanır (`dotnet publish`); IIS yapılandırması bu taslakta anlatılmamıştır (bkz. §11).

## 10. Demo ortamı (isteğe bağlı, kuruluma ait değil)

Depoda yerel sunum için ayrı bir demo düzeneği vardır (`Baslat-IntibakOtomasyonu.ps1`, `demo/`; ayrıntı ve örnek giriş
bilgileri `demo/SUNUM.txt` içinde). Demo, yalnızca yerel adreste (127.0.0.1) çalışır, sentetik veri kullanır ve LocalDB gerektirir.
Gerçek kurulum için kullanılmaz; demo hesaplarının parolaları bu belgede tekrarlanmaz.

## 11. Bu taslakta olmayanlar

### 11.1 Düzenli yedekleme ve geri yükleme provası (işletim adımları; bu çalışmada uygulanmadı)

1. Kurum, yedek sıklığını, saklama süresini, şifreleme anahtarının sorumlusunu ve ayrı depolama yerini belirler. SQL Server hizmet hesabı yalnızca yedek konumuna yazabilmelidir. Yedekleri üretim sunucusuyla aynı diskte tutmayın.
2. SQL Server Agent veya kurumun zamanlayıcısıyla `IntibakOtomasyonu` için `WITH CHECKSUM` tam yedek alın. Her çalışmanın çıkış kodunu ve dosya boyutunu izleyin; `RESTORE VERIFYONLY ... WITH CHECKSUM` sonucunu kaydedin. §7.1 komutları yalnızca elle alınan örnektir.
3. Aynı kurtarma noktasında `Belgeler:Klasor` ve `DataProtection:AnahtarKlasoru` klasörlerinin tutarlı kopyasını alın. Belgeler veritabanı dışında durur; anahtarlar olmadan eski oturum ve bağlantılar çözülemez. Klasörleri erişim izinleriyle birlikte şifreli, ayrı depoya aktarın. Kopyalama sırasında belge yazımını durdurun veya tutarlı dosya sistemi anlık görüntüsü kullanın.
4. Geri yükleme provasını **ayrı, boş bir test SQL örneğinde** yapın. Uygulamayı test ortamında kapatın. Yedek dosyasını doğrulayın; `RESTORE FILELISTONLY FROM DISK = N'<yedek dosyası>'` ile mantıksal dosya adlarını öğrenin. Hedefin üretim örneği olmadığını ve hedef veritabanının boş olduğunu ikinci kişiyle doğrulayın.
5. Test örneğinde `RESTORE DATABASE [IntibakOtomasyonu_Prova] FROM DISK = N'<yedek dosyası>' WITH MOVE N'<mantıksal veri adı>' TO N'<test veri dosyası>', MOVE N'<mantıksal günlük adı>' TO N'<test günlük dosyası>', RECOVERY, CHECKSUM` çalıştırın. `REPLACE` kullanmayın. Belge ve anahtar kopyalarını yalnızca test ortamı klasörlerine açın; test uygulamasının bağlantı ve klasör ayarlarını bu hedeflere verin.
6. Prova veritabanında şema sürümü, kayıt sayıları ve sentetik bir dosyanın okunmasını doğrulayın; gerçek öğrenci içeriğini rapora yazmayın. Kurtarma süresini, eksik dosyaları ve doğrulama sonucunu kaydedin. Prova ortamının erişimini sınırlandırın ve kurumun imha kuralına göre temizleyin.

### 11.2 Üretim denetimi ve açık işler

- Kodda üretim için `AllowedHosts` ile Data Protection anahtar klasörü açılışta denetleniyor; güvenlik başlıkları, HTTPS yönlendirmesi, HSTS, hız sınırı ve bilinen ters vekil listesi mevcut. Örnek `appsettings.Production.json` yer tutucudur; gerçek alan adı, TLS sertifikası, vekil adresleri, belge klasörü ve SMTP bilgileri kurumca doldurulmalıdır. Bu denetim gerçek sunucuda çalıştırılmadı.
- Üretim sunucusunun disk şifrelemesi, kötü amaçlı dosya taraması, log izlemesi, yedek zamanlayıcısı ve geri yükleme provası kurum altyapısında doğrulanmalı.
- KVKK aydınlatma metni, veri envanteri, saklama/imha süresi, ihlal bildirim zinciri ve belge içeriğinde bulunabilecek T.C. kimlik numarası için kurum kararı eksik. Metin uydurulmadı; gerçek veriyle yayından önce hukuk/KVKK birimi onayı gerekli.
- Erişilebilirlik için ekran okuyucu, gerçek telefon, klavye ve açık/koyu tema turu tamamlanmadı. Resmî yönerge kaynağı ve kampüs görseli kullanım hakkı da doğrulanmalı.

- IIS / Windows hizmeti olarak dağıtım adımları ve TLS sertifikası kurum ortamına göre yazılmalı. §11.1'deki yedekleme ve geri yükleme adımları henüz denenmedi.
- ÖBİS bağlantısı (§5, kodda yok).
- Kurum SMTP sunucusu, alan adı ve bölümün ÖSYM program kodu (kurumdan alınacak).
