# Efe’nin oyuncak çantası (arşiv)

Güncel macerada **Başla** aile hazırlığını açar. Eski bir kayıt oyuncak çantasının başında veya masada bırakılmışsa hazırlık odasında devam eder. Aşağıdaki tasarım, eski taşıma prototipini ve karakterlerin el temasını incelemek için saklanmıştır.

Ada, Efe’nin yanına yürür ve oyuncak çantasını sehpada bulur. Oyuncu çantayı sapından kendine çeker. Minderlerin arasında çantayı yan çevirebilir veya geniş taraftan dolaşabilir. Ada çantayı oyun masasındaki ağaç işaretine bırakınca ev hazırlığı açılır. Çantadaki tahta parçaları daha sonra Efe’nin köprü oyununda kullanılır.

Bu başlangıç aile planını kendiliğinden öğrenilmiş saymaz. Seçimler sonraki hazırlıkları tamamlamaz. Önceki macera sürümünün kaydında intro anahtarları yoksa var olan ilerleme korunarak bu giriş atlanır; Yeni Oyun girişi baştan oynatır.

- Sahne dışında runtime C# yazılmaz: native Visual Scripting, mevcut hareket bileşenleri, NavMeshObstacle ve fizik sorguları kullanılır.
- Çanta yaklaşık 55 cm genişliğinde ve 24 cm derinliğinde. Yuvarlatılmış kanvas gövdesi, dikili ön cebi, üst fermuarı ve iki dokuma sapı var. Ön cepteki ağaç arması masadaki işaretle eşleşir.
- Ada’nın elleri yürürken ve çantayı döndürürken kendi sapını tutar. İki minder arasında 46 cm boşluk vardır. Oyuncu geniş yüzle takıldığında çantayı yan çevirebilir.
- Başlangıçtaki sehpa çantanın tabanına temas eder. Masaya yürünebilir yaklaşma noktası (1.4, 0, -3.2). Bırakma yüksekliği masa yüzeyi ve modelin tabanından hesaplanır.
- İlk sefer için içerik hedefi 1–2 dakikadır; gerçek çocuk süresi ayrıca ölçülmelidir. Otomatik çözüm süre kanıtı değildir.
- Kalıcı durum: IntroDone, IntroStage, IntroOrientation, IntroRoute, IntroCourseCleared, IntroEfeWaiting. Yarım alma/bırakma güvenli küçük eylemin başına döner.

Kabul: iki taşıma rotası; dar geçişte erken durma; dönünce geçebilme; hizasız bırakmanın reddi; duraklatma ve kayıt; hazırlıkların istemeden tamamlanmaması; elde ve masada gerçek temas; üç dikey oran. Bu dosya tasarım kaydıdır; uygulama ve test kanıtı `ClientExports/YanYana/Reports/intro-integration.md` altında tutulur.
