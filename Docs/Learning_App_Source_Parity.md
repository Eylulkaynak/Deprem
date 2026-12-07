# Ana uygulama karşılaştırması

28 Kasım 2026. Referans, masaüstündeki `Deprem/portrait-puzzle-demo` projesinin `f0452cdc461fa21966a7179bcd28bf4a5c5dd92a` revizyonudur. Karşılaştırma hedefi Unity'de açılış sahnesi olan `Assets/LearningApp/Scenes/Deprem_App.unity`.

| Orijinal ekran veya sistem | Unity ana uygulamasındaki karşılığı |
| --- | --- |
| BootScene, üst ve alt gezinme | Kurumun açılış Timeline'ından sonra çocuklar dört sekmeli haritaya, yetişkinler üç sekmeli ders okuyucusuna girer. Oyuncu modunu üst soldan değiştirir. Seri, rozet sayacı ve ayarlar aynı şerittedir. Sayfalar ve açılır pencereler giriş animasyonu kullanır. Üç 3D oyuna giriş ve dönüşü mevcut sahne yöneticisi yürütür. |
| createAnimatedBackground, pressable | Çocuk ekranlarında orijinal oyunun pastel zemini, hareketli şeritleri, Yellow Candy yazı tipi ve renkli düğmeleri kullanılır. Yetişkin okuyucusunun çizgili kâğıdı, rozet sayacı ve mod düğmesi orijinal yetişkin ekranından gelir. |
| EducationScene | Yeni çocuk profili oyun logosu ve 21 duraklı ders haritasıyla açılır. Düğmeye dokununca dersin önizlemesi, yarım kalan derste ise kayıtlı adım açılır. Listede çalışmayı seçen oyuncunun tercihi saklanır. Bilgi kartında orijinal kısa metin okunur ve sesli anlatım düğmesi kayıtlı açıklamayı oynatır. Üç can, yanlışta tekrar ve doğru cevap başına 20 ders puanı vardır. |
| AdultEducationScene | Yetişkin moduna geçince 28 ders ve test kartından son okunan sayfa açılır. Önceki ve sonraki sayfalar arasında gezinmek çocuğun yarım kalan dersini korur. |
| LevelSelectScene, progress.js | Çanta, ayırma, eşleştirme, doğru davranış, tehlike bulma, yakalama, sıralama ve hafıza. En ileri tamamlanan oyundan sonraki oyun açılır. Çocuk ve yetişkin kayıtları ayrıdır. Eski sürümde sırasız tamamlanan oyunlar erişilebilir kalır. |
| GameScene | İlk iki oyunda örnekli başlangıç. Çanta oyununda bekleyene veya üst üste üç yanlış seçim yapana ipucu, doğru eşyayı seçene kullanım nedeni. Çocuk modundaki görsel yönergeler ve sesli anlatım da kullanılabilir. Hafızada tekrar gösterme ve yakalamada kaçan iyi eşyanın yeniden gelebilmesi özgün tek oyunculu davranışı izler. |
| ResultScene | Üç yıldız yuvası, sıralı yıldız ve konfeti animasyonu, tur süresi, puan, hata, hız ve isabet bonusları. Sonuçtan sıradaki oyuna, tekrara veya oyun listesine geçilebilir. Meydan okuma sonucu kendi listesine döner. |
| achievements.js, AchievementsScene | Orijinal 26 koşul ve sembol. Yeni rozetler sonuçta gösterilir, oyunlarda kartlar dokunarak ilerler. Albüm altışar rozet gösterir. Kazanma zamanı ve görülme durumu profil bazında saklanır. Eski kayıttan anlaşılabilen rozetler açılır ve geçmişe tarih atanmaz. |
| daily.js, audio.js | Aynı gün tekrarında seri artmaz. Ders ve oyun etkinlikleri günlük seriye işlenir. Tıklama, doğru, yanlış, bölüm bitirme ve rozet sesleri, kaynak uygulamanın ses tariflerinden önceden WAV dosyalarına aktarıldı. |
| MenuScene, users.js | Mevcut aile profilleri, isim düzenleme ve profil değiştirme. Cihaz sıralaması seçilen yaş modunda puan, yıldız ve tamamlanan oyun sayısına göre hesaplanır. Yetişkin modunda aynı cihazdaki çocuk oyunlarının sonuçları ve yanlış cevaplar görülebilir. |
| FriendsScene, social.js | Cihaz içi oyuncu kodu, ad/kod ile arkadaş listesi, arkadaş başına puan hedefi, devam eden meydan okumaya dönüş ve son sonuçlar. Hedefi oyun belirler. İki kişinin gerçekten bağlandığı canlı yarış ve sunucu sıralaması ayrı girişten çalışır. |
| PersonalPlanScene, GuideScene | Altı plan alanı, 12 hazırlık maddesi, ikisinin de tamamlanma sayıları. İki yaş modu için toplam 16 rehber kartı, önceki/sonraki gezinmesi ve isteğe bağlı anlatım. |
| SettingsScene, notifications.js | Müzik, efekt, ses düzeyi, hakkında, kaynak bağlantıları, onaylı veri sıfırlama. Saat 07.00–22.00 arasında seçilir. Android ve iOS'ta aynı kimlikli tek günlük hatırlatma zamanlanır. Android'de cihazın yeniden başlatılmasından sonra planın kurulması etkinleştirilmiştir. |

## Puanın hesabı

Çanta 120, ayırma ve yakalama 95, eşleştirme, test ve hafıza 110, sıralama 115 ve tehlike bulma 125 puan kazandırır. Bu değer tamamlanan doğru hamle sayısıyla çarpılır. Yakalamada hedef süre 42 saniyedir. Ayırmada hedef 10 saniye artı hamle başına 4 saniye, diğer oyunlarda 10 saniye artı hamle başına 5 saniyedir.

Hedef süreden kazanılan her tam saniye 18 puandır. İsabet bonusu 180 puandan başlar ve her hatada 60 azalır. Her iki bonusun alt sınırı sıfırdır. Hedef sürede hatasız bitirmek üç yıldız verir. En fazla bir hata ve hedef sürenin yuvarlanmış %135'i içinde bitirmek iki yıldız verir. Diğer tamamlanan turlar bir yıldız alır.

Unity uygulamasının mevcut XP kuralı da geçerlidir. Bir dersin ilk tamamlanması 30 XP, bir oyunun ilgili yaş modunda ilk tamamlanması 20 XP kazandırır. Tekrarlar en iyi puanı ve yıldızları yükseltebilir.

## Kayıt ve platform kararları

- Hatırlatma ilk kurulumda kapalıdır. Oyuncu açınca işletim sisteminden bildirim izni istenir. Saat değişikliğinde aynı bildirim güncellenir, kapatılınca iptal edilir.
- Sıfırlama seçilen profil veya cihazdaki tüm profillerin öğrenme verilerine uygulanabilir. Yerel kimlikler, ses tercihleri ve mevcut veli bağlantıları korunur.
- Phaser kaynağı `com.deprem.readybag`, Unity uygulaması `com.deprem.egitim` kimliğini kullanır. Eski Unity profil ve yedekleri desteklenir. Ayrı uygulamanın özel tarayıcı deposu için aktarım yapılmaz.
- Yerel sıralama ve çevrimdışı meydan okuma cihaz verisiyle çalışır. Sunucuda tutulan gerçek yarış sonucunu ve puanını mevcut servis belirler.
- Eski Unity raporunda yaş modu olmayan bir yanlış yanıt, soru yalnız bir yaş grubunun içeriğinde bulunuyorsa o gruba atanır. Ortak sorular genel yanlış listesinde kalır. Eşit sayıdaki yanlışlarda en son tekrarlanan soru önce gösterilir.

## Doğrulama

Kaynağın içerik içe aktarıcısı geçici bir klasörde çalıştırılarak katalog alan alan karşılaştırıldı. 49 ders, iki modda 16 oyun tanımı, 73 görsel anahtarı, 25 eşya, 16 rehber, 26 rozet, altı alan ve 12 kontrol maddesi eşleşti. Üç çanta ipucu ve 12 eşyanın açıklaması da aynı kaynaktan alındı.

Unity 6000.0.58f2'de 50 editör testi geçti. Bunların 24'ü ana uygulamayı, 13'ü aile modelini, 12'si çevrimiçi oyunu, biri iki istemci arasındaki veli bağlantısını kapsar. Son test projedeki yerel test posta kutusuyla hesap açma, paylaşım izni, erişimi geri alma ve çevrimdışı ilerleme kaydını doğruladı. [Editör test sonuçları](../ClientExports/DepremApp/OriginalLook/editor-tests.xml)

Unity Play Mode'da geçici bir profille çocuk ve yetişkin modlarındaki sekizer kısa oyun arayüzden tamamlandı. Çanta oyununda bir eşya rafa dokunup çantaya sürüklenerek teslim edildi. Yakalama oyunu işaretçi olaylarıyla oynandı. Haritanın 21 durağı, dersten ayarlara gidip dönüş, sıradaki oyuna geçiş, tekrar ödülü ve 26 rozetin eski kayıttan geri yüklenmesi doğrulandı. Üç 3D oyuna girilip aynı eğitim kaydına dönüldü. Sekiz oyun kartı hem 1080×1920 hem 1080×2340 dikey ekrana sığdı. [Play Mode sonuçları](../ClientExports/DepremApp/OriginalLook/play-mode.txt)

Karşılaştırma görselleri çalışan Phaser uygulaması ve Unity'nin dikey Game View kayıtlarından hazırlanmıştır. Ödül videosu yıldızların gelişini ve ardından açılan rozet kartını gösterir. [Ana ekran](../ClientExports/DepremApp/OriginalLook/ana-ekran-karsilastirma.png) · [Oyun ekranları](../ClientExports/DepremApp/OriginalLook/oyun-akisi.png) · [Ders ve profil](../ClientExports/DepremApp/OriginalLook/ders-ve-profil.png) · [Ödül videosu](../ClientExports/DepremApp/OriginalLook/odul-play-mode.mp4)

Bildirim izni, kilit ekranında gösterim ve cihaz yeniden başlatıldıktan sonraki teslim, fiziksel Android ve iOS cihazlarında ayrıca doğrulanmalıdır.
