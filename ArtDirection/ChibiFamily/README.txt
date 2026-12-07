CHIBI AİLE — GÖRSEL İNCELEME REVİZYONU
17 Kasım 2026

Karakterler: Can (erkek çocuk), Ece (kız çocuk), Anne, Baba.
Bu çalışma Unity Assets dizininin dışında tutuldu. Oyun sahnelerine eklenmedi;
runtime C# yazılmadı; APK, iOS veya başka bir oyun build'i alınmadı.
Mevcut kullanıcı onayı anlamına gelmez; görsel inceleme için hazırlanmıştır.

GÖRÜNTÜLEME
Review/Family_Mobile.png: Gerçek mobil meshlerin birlikte renderı.
Review/Family_Mobile.blend: Aynı dört karakterin düzenlenebilir inceleme sahnesi.
Review/Expressions_Review.png: Mobil mesh üzerinde altı yüz kontrolü.
Review/HairFit_Family.png: Düzeltilmiş saç bağlantılarının ortak yakın planı.
Review/HairFit/<karakter>/Mobile_*.png: Önden, üç çeyrek ve yandan saç kontrolü.

SAÇ OTURMA DÜZELTMESİ
Saçların başlangıçtaki alın/şakak boşlukları gerçek kafa yüzeyine göre kapatıldı.
Saç altlığı şakak boyunca yeniden oturtuldu; ışıklar ve gölge ayarları korunarak
karşılaştırıldı. Mobil sadeleştirmede bağlı saç yüzeyleri bütünüyle korunur.
HairFit.json kaynak mesh ölçümlerini, MobileRootContact.json mobil meshteki
iç kök teması, Head kemiği ağırlıkları ve mimik sırasında saç konumu kontrolünü
kaydeder. Before_* görselleri ve Hair_Before.blend düzeltme öncesi kayıtlardır.

HER KARAKTERİN Portable KLASÖRÜ
*_Mobile.fbx / *_Mobile.glb: Tek mesh, tek malzeme, yaklaşık 24.000 üçgen.
*_Rigged.blend: Düzenlenebilir iskelet, ayrıntılı LOD0 ve mobil LOD1.
BaseColor.png / Roughness.png: 2048 x 2048 doku atlasları.
Validation.json: Poligon, kemik, ağırlık ve yüz kanalı sayımları.
ExportVerification.json: FBX/GLB yeniden içe aktarma kontrolleri.

39 kemik: 21 gövde kemiği ve 18 yüz/root kontrol kemiği.
Çene, gözler, üst/alt kapaklar, kaşlar, dudaklar ve yanaklar kontrol edilebilir.
Sekiz şekil anahtarı: Blink_L, Blink_R, Smile, Mouth_A, Mouth_E, Mouth_O,
Worried, Surprised. Her köşede en fazla dört normalize kemik ağırlığı bulunur.
Portable Blender dosyalarında 1–180. karelerde 24 fps yüz denemesi vardır.
20. kare yalnızca çene kemiğini hareket ettirir; 120. kare göz kırpma testidir.
Cihaz performansı ve Unity içindeki görünüm bu incelemenin kapsamına alınmadı.

KAYNAK VE DEĞİŞİKLİK KAYDI
Bu set bütünüyle sıfırdan yontulmuş dört karakter olarak sunulmamalıdır.
Gövde, kıyafet ve saçların başlangıç geometrisi projedeki ApprovedStyle
Efe, Ada, Derya ve Emre kaynaklarından türetildi. Kaynak dosyalar değiştirilmedi.
Yeni yüz topolojisi, gözler/kapaklar, ağız içi, diş/dil, kaşlar, burun,
kulak/boyun geometrisi, yüz iskeleti, mimikler ve mobil kopyalar burada üretildi.
Saç kökleri onarıldı; çocuk kıyafet paleti ve ortak malzemeler düzenlendi.

Kaynak lisans kaydı:
Assets/Story/Characters/MeshyFamily/SOURCE_AND_LICENSE.md
Bu kayıtta seçilen lisans CC BY 4.0, atıf metni “Model created with Meshy”dir.
Bu türetilmiş çalışmayla birlikte kaynak atıf ve lisans kaydı korunmalıdır.
Yeni dosyalar, kaynak kaydındaki lisansı değiştirmez.

Üretim araçları: Tools/ChibiFamily/*.py (yalnızca çevrimdışı Blender işlemleri).
