YUVARLAK SAÇ REVİZYONU — V2
17 Kasım 2026

ÖNCEKİ SÜRÜM KORUNUYOR
ArtDirection/ChibiFamily klasörü önceki sürümdür. Dosyaları değiştirilmedi.
PreviousVersion.json bu klasörün dosya adlarını ve SHA-256 özetlerini kaydeder.
V2 ayrı klasörde tutulur; önceki Blender/FBX/GLB modellerine dönülebilir.

V2 İNCELEME
Review/Anne_Comparison.png: Anne karakterinin önceki ve yeni saçları, aynı
poz, ışık ve kamera altında yan yana.
Review/Family_RoundedHair_v2.png ve .blend: Dört karakterin birlikte incelemesi.
Review/<karakter>/: Önden, üç çeyrek ve yandan gerçek 3D model renderları.
<karakter>/<karakter>_RoundedHair_v2.blend: Saç revizyonunun düzenlenebilir modeli.

DEĞİŞİKLİKLER
Saç çizgileri yeniden biçimlendirildi; kaynak tutamların sert köşeleri
yuvarlatıldı ve katman geçişleri birleştirildi. Annenin ön ayrımı ve omuz
hizasındaki arka saç hacmi yeniden modellendi. Eski gövde meshinde kalan
ense saçı yüzeyleri aynı malzemeye alınıp yeni saçın içine oturtuldu;
kıyafet yüzeyleri silinmedi. Yüz geometrisi, mimik
kanalları ve iskeletin dinlenme pozu korunur.

Bu dosyalar görsel inceleme revizyonudur. Unity sahnelerine eklenmedi;
runtime kodu, APK veya iOS build'i üretilmedi. V2 için mobil LOD, atlas ve
FBX/GLB paketi henüz hazırlanmadı. Önceki mobil paket olduğu gibi korunur.
Validation.json eski dosyaların, yüz/mimik geometrisinin ve rig'in
korunduğunu; saçın Head kemiğine bağlı ve kapalı yüzeyli olduğunu kaydeder.

KAYNAK
Gövde, kıyafet ve başlangıç saç geometrisi önceki ChibiFamily sürümündendir.
Tamamı sıfırdan üretilmiş bir karakter seti olarak sunulmamalıdır.
Kaynak atıf: Model created with Meshy.
Kaynak lisans kaydı: Assets/Story/Characters/MeshyFamily/SOURCE_AND_LICENSE.md
Bu kayıtta seçilen lisans CC BY 4.0'dır. Kaynak atıf ve lisans kaydı korunmalıdır.

Çevrimdışı üretim araçları: Tools/ChibiFamily/rounded_hair_v2.py,
review_rounded_hair_v2.py ve verify_rounded_hair_v2.py.
