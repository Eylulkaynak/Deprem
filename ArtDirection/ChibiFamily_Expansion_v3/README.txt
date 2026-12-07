CHIBI AİLE — BEŞ YENİ KARAKTER / V3

Onaylanan yuvarlak saçlı v2 ailesinden türetilmiş, düzenlenebilir 3D karakterler.
Her karakterin ayrı saç geometrisi, renkleri ve beden/yüz oranları vardır.

Mina   — Kız çocuk; çift topuz, lavanta kapüşonlu üst, açık sıcak ten.
Ali    — Erkek çocuk; kısa kıvırcık saç, hardal kapüşonlu üst, koyu sıcak ten.
Deniz  — Genç; karşı yöne ayrılmış saç ve atkuyruğu, kiremit üst, koyu pantolon.
Nermin — Büyükanne; orta ayrım ve ensede topuz, ince yuvarlak gözlük, küçük küpe.
Kemal  — Büyükbaba; kısa geriye taranmış gümüş saç, bıyık, zeytin yeşili üst.

İNCELEME
Review/Five_Characters.png ve .blend: beş karakterin boydan görünümü.
Review/Five_Faces.png ve .blend: saçları ve yüzleri gösteren yakın görünüm.
Review/Expression_Check.png ve .blend: farklı yüz ifadelerinin kontrolü.
Review/<Ad>/ : önden, yandan, üç çeyrek ve boydan ayrı görüntüler.
<Ad>/<Ad>.blend: karakterin yerel Blender dosyası; dokular paketli.
<Ad>/Character.json: kaynak, boyut ve nesne kaydı.
Validation.json: kemik, ağırlık, ifade, saç yüzeyi ve eski dosya kontrolleri.

RİG VE KAPSAM
Her karakter 39 kemikli ortak aile rigini ve 8 yüz ifadesini taşır:
Blink_L, Blink_R, Smile, Mouth_A, Mouth_E, Mouth_O, Worried, Surprised.
Yüz, saç ve aksesuarlar değiştirilmiş oranlarla birlikte riglenmiştir.
Bu paket görsel inceleme içindir. Unity sahnesine eklenmemiştir.
APK, Xcode projesi veya yeni oyun build'i üretilmemiştir.
Mobil LOD/atlas ve FBX/GLB dışa aktarımı bu inceleme paketinin kapsamı değildir.
Önceki ChibiFamily ve ChibiFamily_RoundedHair_v2 dosyaları korunmuştur;
SHA-256 kayıtları PreservedVersions.json içindedir.

KAYNAK VE ATIF
Gövde ve giysi temel modelleri projenin mevcut Meshy ApprovedStyle
karakterlerinden gelir; v2 ailesinin yeni yüz topolojisi ve rigini kullanır.
Bu çalışma tamamen sıfırdan modellenmiş bir set olarak sunulmamaktadır.
Yeni saçlar ve aksesuarlar bu varyantlar için çevrimdışı Blender'da üretilmiştir.
Projedeki kaynak lisans kaydı: Assets/Story/Characters/MeshyFamily/SOURCE_AND_LICENSE.md
Bu kayıt, üretimde seçilen lisansı CC BY 4.0 olarak belirtir.
Kaynak atfı: Model created with Meshy

YENİDEN ÜRETİM
Tools/ChibiFamily/expand_cast_v3.py --name <Ad>
Tools/ChibiFamily/review_cast_v3.py --mode lineup|portraits|expressions
Tools/ChibiFamily/verify_cast_v3.py
Betikler Blender 5.2 Python API'si ile çalışır; Unity çalışma zamanı kodu değildir.
