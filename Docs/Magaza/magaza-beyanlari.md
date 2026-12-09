# Deprem Kahramanları mağaza beyanları

9 Aralık 2026 · Çocuk ve yetişkin modları · Yerel profiller ve oda kodlu bilgi yarışması

| Alan | Bu sürümün kapsamı |
| --- | --- |
| Uygulama erişimi | Çocuk ve yetişkin dersleri, oyunlar, günlük tekrar ve hazırlık planı giriş yapmadan açılır. Oda kodlu yarışma için internet ve aynı odaya katılan iki oyuncu gerekir. [İnceleme adımları](magaza-metinleri.md#inceleme-notu) |
| Hesap oluşturma ve silme | Bu sürümde sunucu hesabı açılmaz. Cihazdaki profili veya öğrenme kaydını yönetmek için uygulama ve cihaz depolama ayarları kullanılır. Önceki test kayıtları için destek yolundan silme talebi alınır. Data Safety içindeki silme soruları yine doldurulur. [Google Play hesap silme](https://support.google.com/googleplay/android-developer/answer/13327111) |
| Cihazda işlenen veriler | Profil adı, mod, ders ve oyun ilerlemesi, yerel pratik arkadaş listesi, puan, rozet, aile planı, telefon ve sağlık notları cihazdadır. Uygulama bu değerleri quiz sunucusuna göndermez. İşletim sistemi yedekleme ayarları ayrıca geçerlidir. |
| Sunucu verileri | Kodlu quiz için geçici oturum anahtarı, oda/maç durumu, kategori, hazır oyları, yanıtlar, süre ve puanlar HTTPS üzerinden gelir ve bellekte işlenir. Oda kapanınca silinir. IP tabanlı kabul sayacı yaklaşık bir dakika bellekte kalır. Barındırma altyapısının kayıt kapsamı ve süreleri teyit edilir. [Play Veri Güvenliği](https://support.google.com/googleplay/android-developer/answer/10787469) · [Apple gizlilik alanları](https://developer.apple.com/app-store/app-privacy-details/) |
| Veri toplama seçimi | Geçici işlemenin mağaza tanımına uyup uymadığı, barındırma erişim günlükleri ve varsa paket içindeki SDK’ların gerçek trafiği doğrulanınca seçilir. Yerel profil adı veya aile planı verisi sırf cihazda tutulduğu için toplanmış olarak bildirilmez. |
| Reklam, izleme ve finans | Unity Ads, Analytics ve satın alma kapalı. Kategori ve formlar yalnızca paketlenen işlevlere göre doldurulur. |
| Hedef kitle ve içerik | İlk sürüm 13–15, 16–17 ve 18+ gruplarına yöneliktir. Dersler temel ve ayrıntılı iki ayrı akışta sunulur. IARC'de seyrek ürkütücü sahne ve sesler beyan edilmiştir. Özel quiz odasında kullanıcılar sabit seçeneklerle yanıt verir, numarayla görünür ve serbest metin paylaşmaz. [Google Play hedef kitle kuralları](https://support.google.com/googleplay/android-developer/answer/9867159) |
| Sağlık ve kamu bilgisi | Uygulama afet hazırlığı eğitimidir. Aile planındaki isteğe bağlı sağlık notları yereldir. Sağlık ve resmi kurum formlarını uygulamanın gerçek işlevine göre doldurun. Mağaza metninde bağımsız yayıncı ve AFAD kaynağı belirtilir. [Play sağlık formu](https://support.google.com/googleplay/android-developer/answer/14738291) · [Resmi kaynaklar](https://support.google.com/googleplay/android-developer/answer/9514050) |

Uygulama içi [gizlilik politikası](../../Assets/LearningApp/Resources/LearningApp/Legal/gizlilik.txt) ve [yayımlanacak web kopyası](web/gizlilik.html) bu kapsama göre hazırlanmıştır.
