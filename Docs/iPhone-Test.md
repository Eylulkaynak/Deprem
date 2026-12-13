# Yan Yana’yı iPhone’da deneme

Android sürümüyle aynı oyunları iOS 15 veya üzerini kullanan bir iPhone’a kurmak için Mac’te aşağıdaki adımları izle. Uygulama eğitim ana ekranıyla açılır.

## Mac’i hazırla

1. Unity Hub’dan **6000.0.58f2** sürümünü ve **iOS Build Support** modülünü kur. Xcode’u bir kez açıp ilk kurulumunu tamamla. Xcode sürümün bağlı iPhone’un iOS sürümünü desteklemeli. [Unity’nin iOS kurulum kılavuzu](https://docs.unity3d.com/6000.0/Documentation/Manual/ios-environment-setup.html)
2. Git LFS kurulu bir terminalde depoyu al. İlk Unity açılışında paketlerin ve görsellerin içe aktarılması zaman alabilir.

```sh
git lfs install
git clone --branch codex/yan-yana-60fps https://github.com/Eylulkaynak/Deprem.git
cd Deprem
git lfs pull
```

Mevcut bir kopyan varsa bu dalı açıp `git pull --ff-only` ve `git lfs pull` çalıştır.

## Xcode projesini oluştur

Bu projeyi kullanan Unity penceresini kapat. Deponun kökünden çalıştır.

```sh
bash Tools/iOS/export-iphone.sh
```

Betik her çalıştırmada `Builds/DepremApp/iPhone-…` altında yeni bir klasör açar. Unity dışa aktarımı tamamlayınca Xcode’da `Unity-iPhone.xcodeproj` açılır. Aynı klasördeki `unity-export.log` dışa aktarma günlüğünü, `ios-build-info.txt` sürümü ve sahne listesini içerir. Unity farklı bir yerde kuruluysa `UNITY_EDITOR` ortam değişkenine Unity çalıştırılabilir dosyasının tam yolunu ver.

## Telefona kur

1. Xcode ayarlarında Apple hesabını ekle. iPhone’u Mac’e bağla ve telefonda güven isteğini onayla. Cihaz isterse **Ayarlar → Gizlilik ve Güvenlik → Geliştirici Modu** seçeneğini açıp yeniden başlat. [Apple’ın Geliştirici Modu kılavuzu](https://developer.apple.com/documentation/xcode/enabling-developer-mode-on-a-device)
2. Xcode’da **Unity-iPhone → Signing & Capabilities** altında **Automatically manage signing** seçeneğini aç ve **Team** alanından hesabını seç. Proje kimliği `com.deprem.egitim`. Kişisel takımın bu kimliği kullanamıyorsa yerel test için Xcode’daki uygulama hedefinde takımına ait benzersiz bir kimlik seç.
3. Üst çubukta **Unity-iPhone** şemasını ve bağlı iPhone’u seç. **Product → Run** ile kur. [Apple’ın cihaz üzerinde çalıştırma kılavuzu](https://developer.apple.com/documentation/xcode/running-your-app-on-simulated-or-physical-devices)

## Yan Yana girişini kontrol et

- **Oyunlar → Yan Yana** kartını aç. Kapakta iki çocuğun elindeki harita, oyun başlığı ve ana düğme görünmeli. Ev düğmesi oyun listesine dönmeli.
- İlk oyunda **Başla** ile eve geç. Bir kayıt noktasından sonra tekrar girip **Devam et** ile aynı noktaya döndüğünü kontrol et. **Yeni oyun** ilerlemeyi baştan başlatır.
- Bir kez uygulamayı tamamen kapatıp yeniden aç, bir kez de ana menüden geri dönerek dene. Karttan kapağa ve ana düğmeden ilk oynanabilir kareye geçen süreleri ayrı ölç. Yükleme sırasında belirgin bir duraklama görürsen iPhone modeliyle iOS sürümünü de not et.
