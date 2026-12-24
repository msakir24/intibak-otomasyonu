# İntibak Otomasyonu — Kullanım Kılavuzu (TASLAK)

Tarih: 22.12.2026. Durum: **taslak**. Yalnızca bu depodaki kodda (denetleyiciler ve görünümler) gerçekten bulunan ekranlar ve
işlemler anlatılır; ekran görüntüsü yoktur ve ekranların her düğmesi bu belge için tarayıcıda yeniden denenmemiştir.
Henüz olmayan işlevler en sonda belirtilmiştir. **Yaz okulu modülü varsayılan olarak kapalıdır** (§6).
Bu belge hukuki metin değildir; yönerge hükümleri için ilgili yönergeye bakın.

## 1. Giriş yapma ve parola

- Giriş sayfası: `/Hesap/Giris`. Öğrenciler **öğrenci numarası**, personel **personel numarası** ve şifreyle girer.
  Giriş sonrası kullanıcı rolüne göre kendi alanına yönlendirilir: öğrenci → `/Ogrenci`, komisyon/bölüm başkanı → `/Bolum`,
  sistem yöneticisi → `/Yonetim`.
- **Şifremi unuttum:** giriş sayfasındaki bağlantı kullanılır; doğrulanmış e-postası olan hesaba tek kullanımlık yenileme
  bağlantısı gönderilir. İleti arka planda gönderilir; aynı adrese 2 dakika geçmeden ikinci ileti gitmez. (Kurumun SMTP
  ve e-posta ayarları yapılandırılmış olmalıdır; bkz. `docs/Kurulum-Kilavuzu.md`.)
- **Parola değiştirme (personel):** bölüm ve yönetim panellerinin üst menüsünde "Parola değiştir". Mevcut parola, yeni parola
  ve tekrarı girilir. Yeni parola en az 10, en fazla 128 karakter olmalı ve parola kurallarına uymalı, mevcut paroladan
  farklı olmalıdır. Hatalı mevcut parola denemeleri girişteki gibi sayılır (5 hatada hesap 15 dakika kilitlenir). Değişiklikten
  sonra diğer oturumlarınız en geç 5 dakika içinde kapanır.
- **Öğrencilerde** parola değiştirme sayfası yoktur; parola "Şifremi unuttum" ile yenilenir.
- Hata veya erişim izni olmayan sayfada açıklayıcı bir sayfa görülür. Çıkış, sayfa üstündeki çıkış simgesiyledir.
- Üst çubuktaki simgeyle açık/koyu tema seçilir.

## 2. Öğrenci

### 2.1 Hesap açma
Hesap yalnızca bölümün yüklediği **kayda uygun öğrenci listesinde** bulunan öğrenciler içindir. Giriş sayfasındaki öğrenci
kayıt bağlantısından kurumsal e-posta adresi girilir; adres uygunsa gelen kutusuna 1 saat geçerli, tek kullanımlık
doğrulama bağlantısı gönderilir. Bağlantıyla açılan sayfada parola belirlenir; hesap bu adım tamamlanınca oluşur.
Adres listede olmasa da ekranda aynı bilgi iletisi görünür.

### 2.2 Ekranlar
Öğrenci alanının üst çubuğunda: **Ana Sayfa, Müfredat, Başvurularım, Belgelerim, Profilim**. (Başvurularım açılır menüsü:
tüm başvurularım, yeni muafiyet başvurusu, yaz okulu başvurusu.)

- **Ana Sayfa:** ders muafiyeti başvurusunun durumunu gösteren panel (başvuru yok / taslak / gönderildi), duruma göre
  başvuru yapma, devam etme veya ayrıntı düğmesi ve diğer işlemler. İletiler, gönderilmiş başvurunuzun kayıtlarından
  oluşur. Duyurular için henüz kaynak yoktur, alan boş görünür. GANO yalnızca öğrenci bilgi sisteminden (ÖBİS) gelir;
  bağlantı olmadığı için gösterilmez.
- **Müfredat:** geçerli müfredatın yarıyıl yarıyıl ders listesi ve her dersin ayrıntı/içerik sayfası. Geçerli müfredat
  tanımlanmamışsa liste görünmez.
- **Profilim:** cep telefonu, giriş türü, giriş yılı ve öğretim türü girilir ve kaydedilir. Başvuru yapabilmek için profil
  dolu olmalıdır. Profil, **gönderilmiş başvurunuz yokken** değiştirilebilir (taslak engel değildir).
- **Belgelerim:** başvurularınıza yüklediğiniz belgelerin listesi.
- **Başvurularım:** ders muafiyeti başvurularının listesi.

### 2.3 Ders muafiyeti başvurusu (adım adım)
1. **Yeni muafiyet başvurusu → Taslağı oluştur.** Profil doldurulmamışsa "Profilime git" yönlendirmesi çıkar.
2. **1. Kayıt bilgileri:** geldiğiniz üniversite ve fakülte/program. "Taslağı kaydet" ile kaydedilir; taslak silinebilir.
3. **2. Belgeler ve dersler:** PDF belge yüklenir (yalnızca `.pdf`, en fazla 10 MB; dosyanın içeriği de PDF olmalıdır, uzantısı
   değiştirilmiş dosya reddedilir). **Transkript yüklenmelidir**; transkriptteki dersler (kod, ad, kredi/AKTS veya haftalık
   ders saati, harf notu, yabancı dil bilgisi) elle eklenir. Muafiyet istenen her ders için içerik belgesi seçilmelidir;
   yabancı dilde alınan derste onaylı Türkçe içerik gerekir. Belgeler silinebilir, dersler düzenlenip silinebilir.
4. **3. Muafiyet talebi:** "tüm uygun dersler" ya da "seçilen dersler" seçilir. Seçilen derslerde işaretlemediğiniz
   dersler için neden istemediğinizi gerekçe olarak yazmanız gerekir. Başarısız (FF, F) dersten muafiyet istenemez.
5. **4. Kontrol ve gönder:** sistem eksikleri tek tek listeler; **eksik varsa gönderilemez**. Dilekçe önizlemesi
   (TF-ÖİŞL-03, PDF) bu sayfadan indirilebilir; T.C. kimlik numarası ve imza çıktıda elle doldurulur (sistem T.C. kimlik
   numarası saklamaz). Eksik yoksa bilgilerin doğruluğu onaylanır ve "Başvuruyu gönder" ile gönderilir. Gönderimde başvuru
   **geçerli müfredata** bağlanır; geçerli müfredat tanımlı değilse taslak korunur ama gönderilemez.
6. Gönderilen başvuru, gönderim tarihine göre dönemine yerleşir ve komisyona düşer. Komisyonun değerlendirmesi ile Fakülte
   Yönetim Kurulu kararı ayrı şeylerdir; komisyon kararı kesin sonuç değildir.

Yalnızca kendi başvurunuzu, belgelerinizi ve dilekçenizi görebilirsiniz; başka öğrencinin kaydı "bulunamadı" döner.

## 3. Komisyon üyesi / komisyon başkanı

Giriş sonrası `/Bolum` açılır: **dönemler** sayfası. Başvurular **dönem seçilmeden listelenmez**; dönem seçilince o dönemin
**gönderilmiş** başvuruları görünür (taslaklar personele görünmez). Güncel dönem işleme açıktır; **arşiv dönemleri yalnızca
görüntülenir** (değerlendirme, yazı ve öğrenci adına başvuru kapalıdır).

- **Başvuru listesi:** arama (ad soyad, öğrenci no, başvuru no, yazı sayısı), durum ve süre süzgeci; süzgeçle aynı sonuçlar
  **CSV** veya **Excel** olarak indirilebilir. Durumlar: Yeni, İnceleniyor, Karar hazır, Üst yazı hazır, Dekanlığa gönderildi.
  Komisyonun karar hazırlama süresi (iş günü) listede ve ayrıntıda izlenir.
- **Başvuru ayrıntısı:** öğrenci ve kayıt bilgileri, transkript dersleri, yüklenen belgeler (PDF olarak açılır).
  Yalnızca komisyon üyeleri/başkanı için değerlendirme formları:
  - **Eşleştirme:** transkriptteki ders(ler) ile bölüm müfredatındaki ders(ler) eşleştirilir; her eşleştirme için karar
    verilir. Eşleştirme kaydedilir veya kaldırılır.
  - **Komisyon notu** kaydedilir; karar PDF ve Excel'inde yer alır.
  - **Kararı tamamla:** tüm talep edilen derslerde karar girilmeden tamamlanamaz; muaf AKTS'ye göre **intibak sınıfı** ve
    yarıyıl kurallarla hesaplanır (yüzde elli sınırı vb. aşılırsa tamamlanmaz). Tamamlanan karar "Karar hazır" olur ve
    **PDF / Excel** olarak indirilebilir. Gerekirse "Yeniden incelemeye aç" ile karar açılır.
  - Her form sayfanın sürüm damgasını taşır; başkası aynı başvuruyu değiştirmişse sayfayı yenileyip yeniden deneyin.
- **Gelen ve üst yazılar** (dönem sayfasından): gelen yazının sayısı ve tarihi kaydedilir ve yazıyla gelen başvurular
  seçilir (sürenin başlangıcı gelen yazı tarihidir). "Karar hazır" başvurular seçilip toplantı tarihi/saati ve yazı
  tarihi girilerek **üst yazı** hazırlanır; aynı gelen yazıdaki başvurular tek üst yazıda birleşebilir, ek sayısı seçilen
  karar sayısıdır, ilgili gelen yazılar yazıda yer alır. Üst yazı kaydedilince seçilen kararlar ve ilgili gelen yazılar
  düzenlemeye kapanır. Üst yazı PDF olarak indirilir; "Gönderildi olarak işaretle" ile dekanlığa gönderildiği kaydedilir.
- **Öğrenci adına başvuru:** yazıyla gelen öğrenciler için çoklu öğrenci ve ders girerek başvurular toplu kaydedilir. Eksik
  veya hatalı belge/ders bilgisi olan grup kaydedilmez.
- **Belge ayarları** (komisyon başkanı ve bölüm başkanı): üst yazı şablonu ve komisyon üyeleri/imza bilgileri; kaydetmeden
  önce önizleme yapılabilir.

### 3.1 Yapay zekâ önerileri

Öneriler **karar değildir**: sistem eşleştirme veya karar kaydetmez, puan veya örtüşme yüzdesi göstermez. Kredi, not ve
sınır kontrolleri kuralla yapılır. Model kurum sunucusunda çalışır; dış servise metin gönderilmez. Model kurulu değilse
sayfalar çalışır, "hesaplanamıyor" yazar (kurulum: `docs/Kurulum-Kilavuzu.md` §8).

- **AI görüşü · eşleştirme önerisi** (başvuru ayrıntısı, yalnızca komisyon): henüz eşleştirilmemiş bir transkript dersi (birden fazla
  dersin bir derse sayılması için birden çok) seçilir, istenirse içeriği yapıştırılır ve "AI görüşünü göster" denir. En yakın
  bölüm dersleri sıralanır; yanında kural kontrolü (not, AKTS veya haftalık saat, yüzde elli sınırı) ayrıca gösterilir ve
  sırayı değiştirmez. "Formda seç" yalnızca yeni eşleştirme formunu doldurur; kaydı siz "Ekle" ile yaparsınız.
- **İçerik karşılaştırma** (başvuru ayrıntısındaki bağlantı): karşı dersin içeriği yapıştırılır; en yakın bölüm dersleri ve
  seçilen dersin her konusunun yanında metindeki en yakın konu görünür. "En yakın konu", konunun karşılandığı anlamına
  gelmez. Yapıştırılan metin kaydedilmez. Bölüm başkanı sayfayı görür ama karşılaştırma yapamaz.
- **Başvuru özeti ve not taslağı** (model kullanmaz): kayıtlı sayılar ve "Kontrol edilecekler" listesi gösterilir;
  "Kararlardan gerekçe taslağı hazırla" verilmiş kararlardan bir not taslağını not kutusuna getirir. Kendiliğinden
  kaydedilmez; düzenleyip siz kaydedersiniz.
- İlk öneri veya karşılaştırma model yüklendiği için bir iki dakika sürebilir.
- Belge türü doğrulaması ve transkript okuma **yoktur**; belgeleri komisyon kendisi inceler.

## 4. Bölüm başkanı

- Komisyonun değerlendirmelerini ve yazıları **görüntüler** (dönemler, başvuru listesi ve ayrıntısı, CSV/Excel, karar
  PDF/Excel, belge indirme); değerlendirme formlarını, gelen/üst yazı kaydetmeyi ve öğrenci adına başvuruyu **kullanamaz**.
- **Müfredat** ekranı (bütün panel rolleri görür): müfredat listesi ve ayrıntısı (ders planı, seçmeli havuzlar, yaz okulu
  durumu). **Etkinleştirme ve içe aktarma yalnızca bölüm başkanındadır.** Etkinleştirilen müfredat geçerli olur ve yeni
  başvurular ona bağlanır.
- **Belge ayarları** ekranını komisyon başkanıyla birlikte düzenleyebilir.

### 4.1 Excel'den müfredat aktarımı

"Müfredat → **Excel'den içe aktar**":

1. **Şablonu indirin** ve doldurun. Sayfalar: `Müfredat`, `Dersler`, `Seçmeli Havuzlar`, `Seçim Kuralları`,
   `Havuz Dersleri`; sayfa ve sütun adlarını değiştirmeyin.
2. Dosyayı seçip **Dosyayı denetle** deyin (yalnızca `.xlsx`, en fazla 5 MB). Bu adımda hiçbir şey kaydedilmez.
3. Hata varsa sayfa, satır ve sütunuyla listelenir; dosyayı düzeltip yeniden yükleyin. Uyarılar kaydı engellemez.
4. Hata yoksa özet görünür; onay kutusunu işaretleyip **Müfredatı kaydet** deyin. Önizleme 20 dakika geçerlidir.

Kayıt her zaman **yeni ve geçerli olmayan** bir müfredat oluşturur; mevcut müfredat ve başvurular değişmez. Aynı adla
müfredat varsa dosyadaki müfredat adını değiştirin. Kullanıma almak için ayrıca etkinleştirin.

## 5. Sistem yöneticisi

Sistem yöneticisi yalnızca **Yönetim** alanına girer (`/Yonetim`); başvuru içeriğine, belgelere veya kararlara erişemez.
Tek ekranı **Personel hesapları**'dır:

- Hesap listesi (personel no, ad soyad, rol, durum);
- **Hesabı oluştur:** yeni personel hesabı (komisyon üyesi, komisyon başkanı, bölüm başkanı);
- **Rolü değiştir**; komisyonun tek başkanı olur (yeni başkan atanınca önceki başkan üye olur);
- **Hesabı kapat / Hesabı aç / Kilidi kaldır:** kapalı hesap doğru şifreyle de giremez; yönetici kendi hesabını kapatamaz.
  Kapatma ve açma denetim kaydı bırakır.

Öğrenci hesapları bu ekranda listelenmez. İlk sistem yöneticisi sunucuda komut satırından bir kez oluşturulur
(`docs/Kurulum-Kilavuzu.md` §4.2).

## 6. Yaz okulu (modül açıksa)

**Modül varsayılan olarak kapalıdır.** Kapalıyken yaz okulu ekranları görünmez; öğrenci menüsündeki "Yaz okulu başvurusu"
bağlantısı yalnızca bir "hazırlanıyor" sayfası açar, panel menüsünde yaz okulu çıkmaz. Aşağıdakiler yalnızca kurum modülü
açtığında geçerlidir (kurulum: `docs/Kurulum-Kilavuzu.md` §7). Bu akışın bir kısmı onay bekleyen geçici kurallara
dayanır (kodda `Y-*` olarak işaretli kararlar).

**Öğrenci** (profil dolu ve dönem başvuruya açık olmalı; dönemde bir başvuru):

1. Genel bilgiler (staj, mezuniyet beyanı, daha önce alınan kredi/AKTS) ve transkript (PDF).
2. Almak istenen dersler: her ders için bölüm dersi, karşı üniversite/program/ders bilgileri ve ders içeriği. "Programı ara"
   taban puan tablosundaki programı bulur.
3. Kontrol ve gönder: kontrol sonuçları ("Uygun görünüyor", "Uyuşmazlık var", kontrol edilemedi) gösterilir; bunlar
   karar değildir. Eksik varsa gönderilemez.

Sonuç, dönem yayınlanınca başvuru sayfasında görünür ve (SMTP ayarlıysa) e-postayla gönderilir. **Ön değerlendirmedir**; dersi
alabileceğiniz anlamına gelen kesin onay değildir. Dönem kapalıyken veya sonuç yayınlanmışken taslak salt okunurdur.

**Komisyon:** "Yaz okulu → Dönemler ve başvurular" altından başvuruyu açar, her ders için görüş verir ("Uygun değil" için
gerekçe zorunlu) ve "Kaydet ve değerlendirmeyi tamamla" der. "Açılan dersler" ve "Taban puanlar" sayfalarını komisyon düzenler,
bölüm başkanı görür. **Komisyon başkanı** dönemi başvuruya açar/kapatır ve sonuçları yayınlar. Yayın için dönem kapalı ve
gönderilmiş bütün başvurular tamamlanmış olmalıdır; **yayın geri alınamaz**. Gitmeyen sonuç e-postaları yeniden
gönderilebilir.

**Sonuç listeleri** (yayından sonra, PDF veya CSV): maskeli liste ve maskesiz (Öğrenci İşleri) liste. Maskesiz liste
kişisel veri içerir; her indirme işlem kaydına yazılır. Liste biçimi "taslak biçim" etiketlidir ve kurum/KVKK onayı
olmadan web sitesinde yayımlanmamalıdır.

## 7. Genel kurallar ve güvenlik notları

- Her kayıt değiştiren form anti-forgery ile korunur; öğrenci yalnızca kendi kayıtlarına erişir; personel taslaklara erişemez.
- Belgeler yalnızca PDF'tir (10 MB). Yüklenen belge içeriği yapay zekâ ile okunmaz veya doğrulanmaz.
- Önemli işlemler işlem kaydına yazılır (kim, ne, ne zaman); liste ve karar indirmeleri de buna dahildir. Web'den müfredat
  içe aktarma yalnızca uygulama günlüğüne yazılır.
- Tarihler `gg.AA.yyyy` biçimindedir.

## 8. Henüz olmayanlar

- Yönerge sürümleri ve kural ayarı ekranı.
- Transkriptin otomatik okunması, okunan veride düzeltme akışı ve belge türü doğrulaması.
- ÖBİS bağlantısı (GANO gösterilmez).
- Duyuru yönetimi.
