# App Privacy ve Google Play Veri güvenliği

Deprem Kahramanları · LootBAG Studios · Veli hizmeti ile arkadaş ve yarış hizmetinin açık olduğu sürüm için çalışma sayfası.

İki hizmet açıkken sunucu kullanıcıya bağlı bilgileri saklar. Apple’da **Data Collected**, Google Play’de **Does your app collect or share user data? → Yes** ile başlayın. Bir dersin çevrimdışı çalışması bu cevabı değiştirmez. Mağazaların veri türü ve paylaşım tanımları farklıdır. [Apple veri türleri ve amaçları](https://developer.apple.com/app-store/app-privacy-details/) · [Google Play Veri güvenliği](https://support.google.com/googleplay/android-developer/answer/10787469)

## App Store Connect için kontrol edilen yanıtlar

5 Aralık 2026 tarihli kaynak incelemesinde veli kaydı, izin verme, ilerleme gönderme, arkadaşlık, yarış ve hesap silme yolları kontrol edildi. Aşağıdaki seçimler bu özelliklerin sunulduğu sürüm içindir. [Apple formunun alanları](https://developer.apple.com/app-store/app-privacy-details/) · [App Store Connect’te beyanı yönetme](https://developer.apple.com/help/app-store-connect/manage-app-information/manage-app-privacy/)

| Apple alanı | Seçim ve dayanak |
| --- | --- |
| Data Collection | **Yes.** Veli hesabı, çocuğun paylaşılan ilerlemesi ve yarış hesabı sunucuda saklanır. |
| Data Linked to You · App Functionality | **Name**, **Email Address**, **User ID**, **Gameplay Content**, **Product Interaction**. Veli adı ve adresi, paylaşılan profil adı, hesap kimlikleri, ders ilerlemesi, yarış etkinliği ve sonuçları hesapla ilişkilidir. |
| Other Data Types · App Functionality | İzin kapsamı, bildirim sürümü ve onay zamanı veli hesabına bağlıdır. |
| Tracking | **No.** Uygulamanın işlediği bilgiler reklam hedefleme, reklam ölçümü veya veri komisyoncusu amaçlarıyla kullanılmıyor. |

Veli hesabı doğrudan açılır. İlerleme veya yarışa izin vermek isteyen velinin adresine kurumsal SMTP ile kod ve doğrudan bildirim gider. Etkin izin için ertesi gün geri alma bağlantılı ileti gönderilir. Posta sağlayıcısına çocuk profili veya yarış verisi iletilmez.

| Oyundaki veri ve kullanım | Apple App Privacy | Google Play Veri güvenliği |
| --- | --- | --- |
| Velinin girdiği ad ve e-posta. Hesap açma, giriş ve çocuk bağlantısını yönetme | **Contact Info → Name, Email Address**. Hesapla ilişkili. **App Functionality** | **Personal info → Name, Email address**. **Account management**, **App functionality** |
| Veli ve oyuncu hesap kimlikleri, paylaşılan profil adı | **Identifiers → User ID**, paylaşılan ad için **Name**. Hesapla ilişkili, **App Functionality** | **Personal info → User IDs**, paylaşılan ad için **Name**, hesap ve uygulama işlevleri |
| Veli e-postası, özellik için onay ve zamanı | **Email Address**, **Other Data Types**, hesapla ilişkili, **App Functionality** | **Email address**, hesap yönetimi ve uygulama işlevleri |
| Cihazdaki pratik arkadaş listesi | Cihazda tutulur. | Cihazda tutulur. |
| Kodlu bilgi yarışması | Hesap ve kalıcı kimlik kullanmadan oturum anahtarı, hazır oyları, cevaplar ve puanlar oda süresince bellekte işlenir. Oda üyeleri oyuncu numarası ve maç durumunu görür. | Koda dayalı özel çok oyunculu oyun. Kalıcı kayıt oluşmaz. Sunucu ve barındırma sağlayıcısının uyguladığı teknik kayıtları beyan kapsamında değerlendirin. |
| Çocuk ders özeti, kaldığı adım, tekrar konuları, etkinlik sayısı ve tarihi, puan, yıldız, tur hamlesi, sonuç, skor tablosu | **User Content → Gameplay Content** ve **Usage Data → Product Interaction**. Hesapla ilişkili, **App Functionality** | **App activity → Other actions** (oyun) ve **App interactions** (öğrenme/etkinlik). **App functionality** |
| Parola doğrulama, oturum, IP ve deneme sınırları | Hesap anahtarları profil başına rastgele üretilir. Aile hizmeti IP veya e-postadan türetilen özetleri deneme sayaçlarında tutar. Yarış hizmeti IP’yi bellekte hız sınırı için işler. Bu teknik güvenlik verilerini **App Functionality** kapsamında beyan edin. IP’yi cihaz tanıma veya konum çıkarımı için kullanan ek bir sağlayıcı varsa **Device ID** veya ilgili konum alanını da değerlendirin. | **Account management** ve uygun kayıtlar için **Fraud prevention, security, and compliance**. IP’den konum çıkarımı veya cihaz tanıma yapılıyorsa karşılık gelen veri türünü ekleyin |
| Destek veya silme e-postası, yanıt adresi ve kişinin yazdığı içerik | Mevcut yol kullanıcının e-posta uygulamasıdır. Uygulama içinden destek verisi toplanırsa **Customer Support** ve iletişim verilerini inceleyin. İstisnanın tüm koşullarını kontrol edin | Harici e-posta talebini politikada açıklayın. Uygulama veya gömülü bir destek SDK’sı veri aktarırsa formu o akışla güncelleyin |
| Cihaz içindeki aile planı, ilaç/alerji notları, irtibat telefonu, tek tek ders cevapları, yerel hatırlatma saati | Bu alanlar aile/yarış API’lerine gitmiyor. Sırf cihazda işlendiği için **Health**, **Phone Number**, **Location** veya **Contacts** seçilmez | Bu alanları cihaz dışına gönderen başka yol yoksa plan için **Health info**, **Phone number** veya **Location** işaretlenmez. Arkadaş grafiği yukarıda ayrıca beyan edilir |

Uygulama içi alanları ve sunucuya çıkan veriyi karşılaştırmak için yerel kayıt, aile özeti ve iki sunucunun kayıt şemaları kullanılabilir. [Yerel kayıt](../../Assets/LearningApp/Scripts/LearningProgress.cs) · [Veliye giden alanlar](../../Assets/LearningApp/Scripts/LearningFamilyModels.cs) · [Aile sunucusu](../../Services/Family/server.py) · [Yarış sunucusu](../../Tools/LearningApp/Online/server.py)

## Formdaki diğer kararlar

- **Dağıtım bölgeleri.** Yayıncı ABD App Store’da dağıtım planlamıyor. App Store Connect’te uygulama kaydı açıldığında seçili ülkelerden United States’i hariç tutun. [Apple dağıtım bölgeleri](https://developer.apple.com/help/app-store-connect/manage-your-apps-availability/manage-availability-for-your-app-on-the-app-store/)

- **İsteğe bağlı toplama.** Dersler çevrimdışıdır. Veli ayrıca hesap açar. İlerleme ve yarış için ayrı izin gerekir. Yarışta üçüncü kişilere kalıcı oyuncu kimliği gösterilmez. [Apple beyan ölçütleri](https://developer.apple.com/app-store/app-privacy-details/) · [Play toplama ölçütleri](https://support.google.com/googleplay/android-developer/answer/10787469)
- **Üçüncü taraflarla paylaşım.** Altyapı için barındırma ve kurumsal e-posta işleyenlerini değerlendirin. Yeni ilerleme izinleri yalnızca onay veren veli hesabını kapsar. [Play paylaşım tanımı](https://support.google.com/googleplay/android-developer/answer/10787469)
- **Reklam, takip ve tanılama.** Unity Ads, Analytics, Purchasing ve Crash Reporting kapalı. Player Settings içindeki `submitAnalytics` değeri 0. Android adayında Play Asset Delivery var. Google, içerik tesliminde cihaz meta verisi işlenebildiğini açıklıyor. iOS için başvuruya seçilen sürümün SDK gizlilik raporunu ve gerçek cihaz trafiğini bu yanıtlarla karşılaştırın. [Unity hizmet ayarları](../../ProjectSettings/UnityConnectSettings.asset) · [Oyuncu ayarları](../../ProjectSettings/ProjectSettings.asset) · [Play Asset Delivery veri kullanımı](https://developer.android.com/guide/playcore/asset-delivery) · [Apple veri ve takip tanımları](https://developer.apple.com/app-store/app-privacy-details/)
- **Güvenlik ve silme.** Play’de aktarım sırasında şifreleme cevabını tüm üretim uçları ve SDK’lar için doğrulayın. Veli girişi e-posta ve parola, oyuncu girişi otomatik profil anahtarı kullanır. İki hesap türü için gerçek silme ve web başvurusu çalıştığında ilgili beyanı verin. [İki hesabın yayın durumu](README.md) · [Play hesap silme](https://support.google.com/googleplay/android-developer/answer/13327111)
- **Hedef kitle ve derecelendirme.** Çocuk ve yetişkin içerikleri, kodlu çok oyunculu bilgi yarışması ve iki oyunculu sıralamalı mini oyun ayrı özellikler olarak değerlendirilmelidir. Deprem, yangın, siren ve tahliye sahnelerinin yoğunluğunu son pakete göre değerlendirin. [Play Families](https://support.google.com/googleplay/android-developer/answer/9893335) · [Apple yaş derecelendirmesi](https://developer.apple.com/help/app-store-connect/manage-app-information/set-an-app-age-rating/)
- **Sağlık formu.** Play’in Health apps declaration sorularını son sürümdeki isteğe bağlı ilaç/alerji notu ve afet eğitimi işlevleri üzerinden yanıtlayın. Mağaza açıklaması tıbbi tavsiye, canlı deprem uyarısı veya acil yardım sevki vaat etmemeli. [Google Play sağlık beyanı](https://support.google.com/googleplay/android-developer/answer/14738291)
