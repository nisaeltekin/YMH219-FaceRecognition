# YMH219 - OpenCV ile Yüz Algılama ve Tanıma Uygulaması

Nesne Tabanlı Programlama (YMH 219) dersi için C# ve Windows Forms ile geliştirilmiş, **OpenCV** kütüphanesini kullanan bir masaüstü uygulamasıdır. Uygulama kameradan veya seçilen bir resimden **yüzleri algılar**, kullanıcının eklediği kişilerle **eğitilir** ve yüzlerin kime ait olduğunu **güven skoruyla birlikte tanır**.

## Kullanılan Teknolojiler ve NuGet Paketleri
| Teknoloji | Kullanım amacı |
|---|---|
| C# / .NET 10, Windows Forms | Uygulama ve arayüz |
| **OpenCvSharp4** (NuGet 4.14.0.20261127) | OpenCV'nin C# sarmalayıcısı: görüntü işleme, yüz algılama, LBPH yüz tanıma |
| **OpenCvSharp4.runtime.win** | OpenCV'nin Windows için yerel (native) dosyaları |
| **OpenCvSharp4.Extensions** | OpenCV görüntüsünü (`Mat`) WinForms `Bitmap` nesnesine dönüştürme |
| `haarcascade_frontalface_alt2.xml` | OpenCV'nin hazır Haar Cascade yüz modeli (`Models` klasöründe, projeyle birlikte gelir) |

## Nasıl Çalışır?
1. **Görüntü alma:** Kamera (`VideoCapture`) arka planda sürekli kare okur ya da kullanıcı bilgisayardan bir resim seçer.
2. **Yüz algılama (Haar Cascade):** Görüntü griye çevrilir, büyük resimler küçültülür ve **CLAHE** ile bölgesel ışık dengelemesi yapılır. Böylece arka planda parlak gökyüzü olan fotoğraflarda bile yüzler bulunabilir. Başı hafif yana eğik yüzler için görüntü **-20° ve +20° döndürülerek** de aranır, bulunan kutular orijinal görüntüye geri taşınır ve tekrar eden kutular birleştirilir.
3. **Yüz tanıma (LBPH):** Her kişi için toplanan örnek yüzler 100x100 boyutuna getirilip **LBPH (Local Binary Patterns Histograms)** modeliyle eğitilir. Tanıma sırasında model en yakın kişiyi ve uzaklığı verir. Uzaklık eşik değerinin (80) altındaysa kişinin adı, üstündeyse **"Bilinmiyor"** yazılır. Güven skoru `100 - uzaklık` olarak gösterilir.

## Kurulum ve Çalıştırma
1. Depoyu klonlayın: `git clone https://github.com/nisaeltekin/YMH219-FaceRecognition.git`
2. `YMH219-FaceRecognition.slnx` dosyasını Visual Studio ile açın (NuGet paketleri otomatik yüklenir).
3. **F5** ile çalıştırın.
4. Kamera kullanmak için *Ayarlar > Gizlilik ve güvenlik > Kamera* bölümünden masaüstü uygulamalarına izin verilmiş olmalıdır.

## Kullanım
1. **Kamera Başlat** ile kamerayı açın ya da **Görüntü Seç** ile bir resim yükleyin.
2. Kişinin adını yazıp **20 Örnek Ekle** düğmesine basın; uygulama kameradan otomatik olarak 20 yüz örneği toplar (resim modunda resimden 1 örnek eklenir).
3. En az **iki farklı kişi** için örnek ekledikten sonra **Modeli Eğit** düğmesine basın.
4. Artık algılanan yüzlerin üzerinde kişinin adı ve güven skoru görünür. Uygulama tekrar açıldığında kayıtlı örneklerle model otomatik eğitilir.

## Temel Özellikler
**Yüz algılama**
- Kameradan canlı ve seçilen resim üzerinden yüz algılama
- Yüzlerin etrafına dikdörtgen çizilmesi, birden fazla yüzün aynı anda algılanması
- Algılanan yüz sayısının ve her yüzün sonucunun listede gösterilmesi
- Algılanan yüzleri **ayrı resim dosyaları olarak kaydetme** ve kayıt klasörünü açma

**Yüz tanıma ve eğitim**
- Kişi adıyla örnek yüz toplama (ilerleme çubuğu ile), etiketleri listeleme ve silme
- LBPH ile model eğitme, tanınan yüzde **ad + güven skoru**, tanınmayan yüzde **"Bilinmiyor"** etiketi

**Gizlilik modu**
- Varsayılan olarak açık olan **Gizlilik modu**, ekranda gösterilen yüzleri pikselleştirir; çerçeve, isim ve güven skoru görünmeye devam eder.
- Pikselleştirme yalnızca ekrandaki görüntüye uygulanır. Algılama, eğitim ve tanıma her zaman orijinal görüntüyle yapıldığı için doğruluk etkilenmez.
- README'deki ekran görüntüleri bu mod açıkken alınmıştır.

**Kullanıcı geri bildirimi ve hata yönetimi**
- Başlıkta aktif durumu gösteren gösterge: KAMERA AÇIK / RESİM MODU / KAMERA KAPALI / ÖRNEK TOPLANIYOR
- O an kullanılamayan düğmeler gri ve pasif görünür, alttaki durum çubuğu yapılan işlemi bildirir
- Kamera açılamadığında, Haar Cascade model dosyası bulunamadığında, resim okunamadığında veya eğitim için yeterli kişi olmadığında anlaşılır hata mesajı; uygulama çökmez
- Kamera arka planda çalışır, arayüz donmaz; arayüz meşgulken gelen kareler atlanır

## Sınıf Yapısı
| Sınıf | Görevi |
|---|---|
| `CameraService` | Kamerayı açma/kapatma, arka planda kare okuma, olaylarla (event) kare ve hata bildirme |
| `FaceDetector` | Haar Cascade ile yüz algılama (küçültme, CLAHE, açılı arama, tekrar eden kutuları birleştirme) |
| `FaceRecognizerService` | Örnek yüzleri kaydetme/silme, LBPH modelini eğitme ve tahmin yapma |
| `FaceAnalyzer` | Algılama ve tanımayı birleştiren ana sınıf; eğitim örneği ve algılanan yüzleri kaydetme |
| `FaceResult` | Tek bir yüzün sonucu: konum, etiket, güven skoru, tanınıp tanınmadığı |
| `FaceAppException` | Kamera, model dosyası ve eğitim hatalarını anlaşılır mesajla taşıyan özel istisna sınıfı |
| `Form1` | Arayüz, gizlilik modu ve olay yönetimi |

## Ekran Görüntüleri

### 1. Ana Ekran
![Ana ekran](screenshots/01-ana-ekran.png)

### 2. Kameradan Yüz Algılama (gizlilik modu açık)
![Yüz algılama](screenshots/02-yuz-algilama.png)

### 3. Eğitim İçin Örnek Toplama
![Örnek toplama](screenshots/03-ornek-toplama.png)

### 4. Yüz Tanıma (ad ve güven skoru)
![Yüz tanıma](screenshots/04-yuz-tanima.png)

### 5. Resim Üzerinden Birden Fazla Yüz Algılama
![Çoklu yüz](screenshots/05-coklu-yuz.png)

### 6. Algılanan Yüzlerin Kaydedilmesi
![Yüzler kaydedildi](screenshots/06-yuzler-kaydedildi.png)

### 7. Kamera Açılamadığında Hata Mesajı
![Kamera hatası](screenshots/07-kamera-hatasi.png)

## Gizlilik ve Etik
- Uygulama tamamen **çevrimdışı** çalışır; hiçbir görüntü internete gönderilmez.
- Toplanan yüz örnekleri ve kaydedilen yüzler yalnızca kullanıcının bilgisayarında, `Belgeler\YMH219-FaceRecognition` klasöründe tutulur ve **GitHub deposuna yüklenmez**.
- Etiketler uygulama içinden silinebilir. Yüz tanıma yalnızca izni alınmış kişilerle denenmelidir.

## Bilinen Sınırlamalar / Geliştirme Notları
- Haar Cascade önden bakan yüzlerde iyi çalışır; profilden (yandan) görünen yüzleri ve çok karanlık ortamları algılamakta zorlanabilir.
- LBPH modeli az örnekle eğitildiği için ışık ve açı değişiklikleri güven skorunu düşürebilir; her kişi için farklı açılardan örnek eklemek doğruluğu artırır.
- Eğitim için en az iki farklı kişi gerekir.

## Öğrenci Bilgileri
- **Ad Soyad:** Nisanur Eltekin
- **Öğrenci No:** 250541100