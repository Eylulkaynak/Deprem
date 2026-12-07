# Deprem Kahramanları mağaza yayın dosyası

5 Aralık 2026 · LootBAG Studios · Android ve iOS · `com.deprem.egitim`

İlk mağaza sürümü çevrimdışı eğitim, veli bağlantısı ve arkadaş yarışlarını kapsar. Veli ilerleme paylaşımı ve arkadaş yarışları için ayrı izin verebilir. Veli ve yarış hesapları uygulamadan silinebilir. Her iki mobil istemcinin kullandığı `deprem.lootbagstudios.net`, Frankfurt’taki Deplexo Free test sunucusuna bağlı. [Sunucunun güncel durumu](https://deprem.lootbagstudios.net/health) · [Sunucu kurulumu ve bütçe](../../Services/Mobile/README.md)

## 5 Aralık gizlilik, lisans ve veli kaydı kontrolü

Okul bayrağı dahil 17 CC BY 3.0 modelin kaynakları ve bayrak dokusunun MIT bildirimi oyun içi atıflarda ve yayımdaki belgede yer alır. [Atıflar](https://deprem.lootbagstudios.net/belgeler/atiflar.txt) · [App Privacy seçimleri](magaza-beyanlari.md)

Veli kaydı doğrudan açılır. Yeni özellik izinleri kurumsal SMTP üzerinden ayrı ayrı onaylanır. Özel oda yarışında yalnızca maça ait durum ve puan karşı tarafa gösterilir. [Kurulum ve posta teslim denemesi](../../Services/Mobile/README.md) · [Gizlilik politikası](web/gizlilik.html)

Kontrol edilen App Store Connect hesabında uygulama listesi boştu. Oyun kaydı açıldığında gizlilik beyanı bu kayıtta doldurulabilir. Apple ayrıca yeni uygulama gönderimi için hesap sahibinin güncellenen geliştirici sözleşmesini kabul etmesini istiyor. [App Store Connect uygulamaları](https://appstoreconnect.apple.com/apps) · [Yayıncı hesabı](https://developer.apple.com/account/)

## 28 Kasım herkese açık sunucu denemesi

Wix’te oyun alt alanının CNAME ve doğrulama TXT kayıtları yayımlandı. Deplexo alan adını doğruladı. Android 16 emülatörünün sistem HTTPS istemcisi sağlık kontrolüne ve gizlilik sayfasına geçerli sertifikayla bağlanıp HTTP 200 aldı. Mağaza belgelerinin yedi dosyası sunucudan indirildi ve depodaki kopyalarıyla bayt düzeyinde eşleşti. Veli yarış izni olmayan yeni bir oyuncunun oturum isteği HTTP 428 ile reddedildi. İlk kontrolde sunucu `test` ortamındaydı ve Epic veli doğrulaması yapılandırmayı bekliyordu. [Gizlilik](https://deprem.lootbagstudios.net/belgeler/gizlilik.html) · [EULA](https://deprem.lootbagstudios.net/belgeler/eula.html) · [Hesap silme](https://deprem.lootbagstudios.net/belgeler/hesap-silme.html) · [Destek](https://deprem.lootbagstudios.net/belgeler/destek.html)

## 28 Kasım yerel doğrulaması

Android 16 emülatöründe APK kuruldu. İlk ders ve soru çalıştı, Çantayı Hazırla oyununda eşya seçimi puan kazandırdı. Gizlilik ve hesap silme belgeleri uygulama içinde açıldı. API 36 hedefi, test imzası ve altı ARM64 kitaplığının 16 KB sayfa hizalaması paket üzerinde kontrol edildi. Güncel APK’de Arkadaşlar sekmesinden veli e-posta kaydı ve ülke seçimi emülatörde açıldı. [Android test APK’sı](../../Builds/MagazaKontrol/Android/Deprem-yerel-kontrol.apk) · [Derleme kaydı](../../Builds/MagazaKontrol/Android/android-build-info.txt) · [Veli kayıt ekranı](../../Builds/MagazaKontrol/Android/veli-kayit.png) · [Mağaza görselleri](gorseller/README.md)

38 sunucu testi geçti. Önceki Unity kontrolünde 26 test geçti. Yerel KWS benzetimiyle mobil Chromium tarayıcısı imzalı HTTPS bağlantısından veli hesabını etkinleştirdi. İlerleme izni verilen test profilinin yıldızı veli panelinde görüldü. İki bağımsız yarış istemcisi arkadaşlık isteğini ve özel daveti kabul etti. İkisi de Çantayı Hazırla yarışında aynı kazananı ve 1000–925 sonucunu gördü. Deneme hesapları ile paylaşılan ilerleme kaldırıldı. Android App Bundle içindeki iki hizmet adresi ile gizlilik metni kaynak dosyalarla eşleşti. Gerçek KWS e-postası, herkese açık sunucuda iki cihazla deneme ve mağaza incelemesi bekliyor. [Unity sonuçları](../../Builds/MagazaKontrol/Unity/EditMode.results.xml) · [Uygulama içi senaryolar](../../Builds/MagazaKontrol/Unity/runtime-verification.txt) · [Test sunucusu ZIP](../../Builds/MagazaKontrol/deprem-sunucu-test.zip)

## Hangi içerik nereye gider?

[Mağaza yükleme dosyalarını ZIP olarak aç](../../Builds/MagazaKontrol/Deprem-magaza-dosyalari.zip). Arşiv, herkese açık web belgelerini, form çalışma sayfasını, mağaza metinlerini ve yüklemeye uygun görselleri içerir.

| İçerik | Kullanılacak yer |
| --- | --- |
| [Gizlilik politikası](https://deprem.lootbagstudios.net/belgeler/gizlilik.html) | Play Console ve App Store Connect’te **Privacy Policy URL**. |
| [Hesap ve veri silme](https://deprem.lootbagstudios.net/belgeler/hesap-silme.html) | Play Console **Data safety → Account deletion URL**. Aynı sayfa Apple’ın isteğe bağlı **Privacy Choices URL** alanına da uygundur. Sayfa uygulamayı yüklemeden e-posta talebi başlatır. |
| [Destek](https://deprem.lootbagstudios.net/belgeler/destek.html) | App Store Connect **Support URL**. Play mağaza kaydında destek e-postası **contact@lootbagstudios.net**. |
| [Kullanım koşulları ve EULA](https://deprem.lootbagstudios.net/belgeler/eula.html) | Android için özgün kullanıcı lisansı ve iki platformun çevrimiçi hizmet koşulları. iOS için Apple’ın standart EULA’sı seçildi. App Store Connect’te özel lisans alanını boş bırakın. |
| [İçerik ve lisans bildirimleri](web/atiflar.txt) | EULA sayfasından erişilir. İmzalanacak sürümün içerik listesiyle karşılaştırıp gereken bildirimleri dağıtılan oyun kopyasına da dahil edin. |
| [Mağaza beyanları](magaza-beyanlari.md) · [Mağaza metinleri](magaza-metinleri.md) | İç kullanım. Veri formları, yaş ve içerik soruları, Türkçe mağaza açıklamaları ve İngilizce inceleme notu. |

Yayımlanan dosyaların kaynağı `web/` klasöründedir. HTML sayfalarını, `belgeler.css` ve `atiflar.txt` dosyalarını aynı dizinde koruyun. Sitenin herkese açık, oturumsuz, bölge kısıtlamasız ve ziyaretçi tarafından değiştirilemeyen sayfaları olmalı. Her iki mağaza için gizlilik bağlantısını uygulamadan da erişilebilir yapın. Çocukların metni okuyabilmesini ve dış siteye geçişin, seçilen yaş kategorisinin kurallarına uygun olmasını sağlayın. [Google Play kullanıcı verileri](https://support.google.com/googleplay/android-developer/answer/10144311?hl=en) · [Apple inceleme kuralları 1.3 ve 5.1](https://developer.apple.com/app-store/review/guidelines/) · [Apple lisans seçimi](https://developer.apple.com/help/app-store-connect/manage-app-information/provide-a-custom-license-agreement/)

## Gönderimden önce açık kalan işler

1. **Yayıncı bilgileri ve yetki.** Mağaza markası LootBAG Studios, destek ve gizlilik adresi contact@lootbagstudios.net. Stüdyonun Kalkanlı adresi destek yazışmaları için kullanıldı. Birleşik Krallık sicilindeki şirket LOOTBAG STUDIOS LTD (16481735), kayıtlı adresi 71–75 Shelton Street, Covent Garden, London WC2H 9JQ. Stüdyonun kendi site politikası da bu adresi veriyor. Önceki Play kaydı kişisel geliştirici hesabı gösterdiğinden bu oyunun sözleşme tarafını ve veri sorumlusunu mağaza hesabıyla teyit edin. [Companies House kaydı](https://find-and-update.company-information.service.gov.uk/company/16481735) · [Stüdyonun site politikası](https://www.lootbagstudios.net/privacy-policy) · [Stüdyonun destek adresi](https://www.lootbagstudios.com.tr/Contact.html)
2. **Barındırma ve e-posta.** Test ve üretim veritabanlarını ayırın. Veli onayları için kurumsal SMTP gönderenini tanımlayın. [Sunucu kurulumu](../../Services/Mobile/README.md)
3. **Posta teslimi.** Başvuru öncesinde gerçek posta kutusunda iki özellik kodunu ve ertesi gün gelen izin iptali bağlantısını kontrol edin.
4. **Veli izni.** Doğrulanmış veli ilerleme ve yarış izinlerini panelinden ayrı verir ve geri alabilir. Aynı cihazda tek düğmeyle uygulanır. Başka cihazda 10 karakterli izin kodu girilir. Çocuğun yerel adı yarışlara gitmez. Çocuk/yetişkin içerik seçimi izin vermez. Yaş anketini ve hedef ülkelerde veliye yapılacak bildirimleri imzalı sürüm üzerinden değerlendirin. [Google Play Families](https://support.google.com/googleplay/android-developer/answer/9893335)
5. **Hesap silme.** Profilim → Ses ve profil ayarları → Yarış hesabımı sil ve Veli paneli → Veli hesabını sil yolları çalışır. Uygulamaya erişemeyen kişiler için silme sayfasındaki e-posta yolunu gerçek destek posta kutusuyla doğrulayın. [Apple hesap silme](https://developer.apple.com/help/app-review/guideline-reference/5-1-1-account-deletion) · [Google Play hesap silme](https://support.google.com/googleplay/android-developer/answer/13327111)
6. **İmzalama ve gönderim.** Güncel Android App Bundle (sürüm kodu 3) imzaya hazırdır. Bundletool paketi doğruladı. Paket API 36’yı hedefler, altı ARM64 kitaplığı 16 KB sayfa hizalamasını karşılar ve oyun içeriği kurulumla gelen bir varlık paketindedir. Play Console’da sürüm kodunun kullanılabilirliğini ve uygulamaya kayıtlı yükleme sertifikasını karşılaştırın. Eşleşen anahtarla AAB’nin bir kopyasını `jarsigner` kullanarak imzalayabilirsiniz. Daha önceki kod 2 paketi ve Xcode çıktısı Ekim sürümüne aittir. Güncel iOS gönderimi için Mac üzerinde Xcode ve yayıncı imzası gerekir. [İmzaya hazır AAB](../../Builds/MagazaKontrol/Android/Deprem-imzalanacak-3.aab) · [Android’in AAB imzalama adımları](https://developer.android.com/build/building-cmdline#sign_bundle) · [İmzalı derleme betiği](../../Tools/GooglePlay/Build-InternalTest.ps1) · [Apple gönderim koşulları](https://developer.apple.com/news/upcoming-requirements/?id=04282026a)

## İçerik hakları

Android dahili adayının kullanılan varlıklar listesinde Meshy aile karakterleri, Lexend, Lilita One, Liberation Sans, TextMesh Pro örnek yazı tipleri ve uyarlanmış URP giysi gölgelendiricisi yer alıyor. Bildirim dosyasına proje kaynaklarındaki Meshy atfı, ilgili yazı tipi lisansları ve URP bildirimi alındı. [Karakter atıf kaydı](../../Assets/Story/Characters/MeshyFamily/SOURCE_AND_LICENSE.md) · [Yazı tipi bildirimleri](../../Assets/YanYana/UI/Fonts/Licenses) · [Gölgelendirici kaynağı](../../Assets/YanYana/Art/Shaders/SOURCE.md)

**Electronic Highway Sign** ve **Perfect DOS VGA 437** de aday pakette yer alıyor. Tasarımcıların kendi kullanım izni beyanları atıf dosyasına bağlandı. Son paketteki font sürümlerinin edinim kayıtlarıyla birlikte saklanabilir. [Ash Pikachu Font’un eser sayfası](https://www.dafont.com/electronic-highway-sign.font) · [Zeh Fernando’nun 16 Eylül 2014 tarihli izin açıklaması](https://www.dafont.com/font-comment.php?file=perfect_dos_vga_437)

Anlatım dosyaları uygulamayla birlikte dağıtılıyor. Kullanılan ElevenLabs hesaplarının, sesin ve üretim planlarının bu dağıtıma verdiği hakları doğrulayın. Mağaza paketine giren ücretli varlıklar, ders/görsel kaynakları ve KTMMOB İMO logosu için edinim veya izin belgelerini saklayın. [Anlatım üretim kaydı](../Learning_App_Narration.md) · [Varlık edinim listesi](../Asset_Acquisition_Manifest.md)
