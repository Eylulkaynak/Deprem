DEPREM ORTAK GÖRSEL STANDART

Referans: mevcut Yan Yana stilize 3D karakter ve eşya çizgisi.
Palet: #233C3C koyu yeşil, #FFF6DF krem, #F3BC59 altın, #276165 turkuaz.
Yazı tipleri: Lexend / Lexend SemiBold; belirgin oyun başlıkları için Lilita.
Mobil URP: render scale 1, 2x MSAA, Forward, yumuşak gölgeler.

Sahne/UI üreticileriyle ekranlar yeniden kurulursa sonrasında
Tools > Deprem App > Art > Apply Shared Visual Standard çalıştırılır.
Bu Editor aracı etkin build sahnelerinin görsellerini kaydeder; Adventure referans
sahnesini değiştirmez. USS dosyalarının ortak paleti kaynakta ayrıca korunur.

10 eşya ikonu, ArtDirection/YanYana/Props içindeki .blend kaynaklarından üretilir.
Blender komutu: blender -b -t 8 -P Tools/MobileStyle/render_prop_icons.py -- PROJE_KOKU CIKTI_KLASORU
512x512 şeffaf PNG çıktıları gözden geçirilip mevcut .meta/GUID korunarak
Assets/LearningApp/Resources/LearningApp/Art altındaki aynı isimli PNG'lere aktarılır.
Betik .blend kaynaklarını kaydetmez veya değiştirmez.

Mobil paket için Tools > Deprem App > Prepare Mobile Input, sonra Unity'yi yeniden
başlatın; Build Android APK / Build iOS Xcode Project menülerini kullanın.
Build araçları Editor içindedir. Yeni runtime sınıfı yoktur.
12 Ekim teslimi ve test sınırları: Builds/Mobile_20261012/TEST-KURULUMU.txt
Görsel önizleme: ClientExports/MobileStyle_20261012/Review/index.html
