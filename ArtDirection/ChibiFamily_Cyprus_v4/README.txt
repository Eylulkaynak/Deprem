KIBRISLI CHIBI KADRO — 10 YENİ KARAKTER / V4

Kadro Kıbrıslı. Bu bağlam sonraki karakterler için de kalıcı tasarım notuna
kaydedildi: ArtDirection/ChibiFamily_CHARACTER_DIRECTION.md
Bu on karakter önceki dokuz karakterin üzerine eklenen ayrı varyantlardır.
Yuvarlak saç, yumuşak yüz ve ortak aile rigi korunmuştur.

KARAKTERLER
Doğa  — Kız çocuk; alçak çift kuyruk, küçük çiller, mercan üst.
Ege   — Erkek çocuk; alçak yana taralı dalga, mavi/krem üst.
Lara  — Kız çocuk; yuvarlak kahkül ve bob, küçük toka, bal rengi üst.
Bora  — Erkek çocuk; yumuşak dağınık tutamlar, petrol gözlük, yeşil çizgili üst.
Selin — Genç kadın; orta ayrım ve omuz hizasında dalgalar, deniz yeşili üst.
Ozan  — Genç erkek; ortadan ayrılan saç, mavi çizgili üst, taş rengi pantolon.
Aylin — Yetişkin kadın; kısa asimetrik pixie, mercan yakalı üst, koyu pantolon.
Cem   — Yetişkin erkek; kısa ayrım, küçük çene sakalı/bıyık, kum rengi yakalı üst.
Meral — Orta yaşlı kadın; yuvarlak kıvırcık bob, leylak üst, yeşil pantolon.
Rauf  — Orta yaşlı erkek; açılan saç çizgisi, kır saç, bronz gözlük, zeytin üst.

DOSYALAR
Her karakterin kendi klasöründe paketli dokular içeren .blend ve Character.json bulunur.
Review/<Ad>/ klasöründe önden, yandan, üç çeyrek ve boydan gerçek 3D renderlar vardır.
Review/Cyprus_A_portraits: Doğa, Ege, Lara, Bora, Selin.
Review/Cyprus_B_portraits: Ozan, Aylin, Cem, Meral, Rauf.
Aynı grupların lineup ve expressions dosyaları boydan ve mimik incelemeleridir.
Her toplu önizleme .png ve düzenlenebilir .blend olarak kaydedilir.

TEKNİK KAPSAM
39 kemikli ortak aile rigi; 8 yüz ifadesi; en fazla 4 normalize kemik ağırlığı.
Blink_L, Blink_R, Smile, Mouth_A, Mouth_E, Mouth_O, Worried, Surprised.
Saçlar ve aksesuarlar riglidir. Kıyafet desenleri dinlenme pozuna bağlı koordinatlarla
oluşturulur; animasyonda yüzeye bağlı kalır. Uzun/bob saçların altında kalan kulaklar
görünmez tutulur; kaynak kulak geometrisi dosyada korunur.
Validation.json ve PreservedVersions.json, rig kontrolleriyle eski dosyaların
SHA-256 bütünlük kontrolünün kayıtlarını içerir.

Bu bir görsel inceleme paketidir; Unity sahnesine ekleme, APK/Xcode build'i yoktur.
Yeni mobil LOD, atlas veya FBX/GLB dışa aktarımı henüz yapılmamıştır.
V1, V2 ve V3 dosyaları geri dönüş için değiştirilmeden korunmuştur.

KAYNAK VE ATIF
Gövde/giysi temel modelleri mevcut Meshy ApprovedStyle ailesinden gelir.
Yüz topolojisi, ortak rig ve ifade temeli önceki ChibiFamily çalışmasıdır.
Yeni saç, küçük aksesuarlar, kıyafet renk/desenleri ve oranlar bu varyantlara aittir.
Kaynak lisans kaydı: Assets/Story/Characters/MeshyFamily/SOURCE_AND_LICENSE.md
Bu kayıtta üretimde seçilen lisans CC BY 4.0 olarak belirtilir.
Kaynak atfı: Model created with Meshy

YENİDEN ÜRETİM (BLENDER 5.2)
Tools/ChibiFamily/expand_cast_v4.py --name <Ad>
Tools/ChibiFamily/review_cast_v4.py --group A|B --mode portraits|lineup|expressions
Tools/ChibiFamily/verify_cast_v4.py
Yalnızca çevrimdışı Blender araçlarıdır; Unity çalışma zamanı kodu eklemezler.
