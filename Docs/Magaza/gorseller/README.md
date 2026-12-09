# Deprem Kahramanları mağaza görselleri

Google Play’in Türkçe telefon kaydı için [512 × 512 mağaza simgesi](google-play/simge-512.png) ve [1024 × 500 tanıtım görseli](google-play/tanitim-1024x500.png) hazırlandı. Android derlemesi [acil durum çantalı uygulama simgesini](../../../Assets/LearningApp/Branding/DepremAppIcon.png) kullanır. [Google Play görsel özellikleri](https://support.google.com/googleplay/android-developer/answer/9866151?hl=en)

## App Store

[1024 × 1024 uygulama ikonu](app-store/uygulama-ikonu-1024.png), yuvarlak bir D harfi, turkuaz çatı ve krem kapıdan oluşur. Unity, iPhone ve iPad ikonları için [iOS ikon dosyasını](../../../Assets/LearningApp/Branding/DepremAppIcon-iOS.png) kullanır. App Store ikonu yüklenen derlemeden alır. [Apple ikon yönergesi](https://developer.apple.com/help/app-store-connect/manage-app-information/add-an-app-icon/)

Türkçe mağaza görselleri `76fcd092` iOS simülatör derlemesinden, iPhone 18 Pro Max ve 13 inç iPad Air (M4) ile çekildi. Ekranlar kısa başlıklarla birlikte opak sRGB PNG olarak hazırlandı. Görselleri App Store Connect’te aşağıdaki sırayla ekleyin. [Apple ekran ölçüleri](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications/)

| Sıra | Görsel | iPhone · 1320 × 2868 | iPad · 2048 × 2732 |
| --- | --- | --- | --- |
| 1 | Depreme hazırlığı oynayarak öğren | [Kıbrıs ders yolu](app-store/iphone-1320x2868/01-harita.png) | [Kıbrıs ders yolu](app-store/ipad-2048x2732/01-harita.png) |
| 2 | Hikâyeyi dinle, dersi keşfet | [Sesli ders](app-store/iphone-1320x2868/02-sesli-ders.png) | [Sesli ders](app-store/ipad-2048x2732/02-sesli-ders.png) |
| 3 | Resimli sorularla bilgini pekiştir | [Resimli soru](app-store/iphone-1320x2868/03-resimli-soru.png) | [Resimli soru](app-store/ipad-2048x2732/03-resimli-soru.png) |
| 4 | Acil durum çantanı hazırla | [Çantayı Hazırla](app-store/iphone-1320x2868/04-canta-oyunu.png) | [Çantayı Hazırla](app-store/ipad-2048x2732/04-canta-oyunu.png) |

## Google Play telefon ekranları

Dört dikey ekran görüntüsü Android 16 emülatöründen 1080 × 1920 piksel olarak alındı.

| Dosya | Görsel açıklaması |
| --- | --- |
| [Öğrenme yolu](google-play/01-ogren.png) | Oyuncunun ders yolunu ve bir sonraki adımını gösteren ana ekran. |
| [Acil çanta dersi](google-play/02-acil-canta.png) | Acil durum çantasının içeriğini anlatan sesli ders. |
| [Çanta sorusu](google-play/03-canta-sorusu.png) | Oyuncu, el feneri ile oyuncak arasından çantaya koyacağı eşyayı seçiyor. |
| [Çantayı Hazırla](google-play/04-cantayi-hazirla.png) | Oyuncu ilk yardım çantasını seçerek 120 puan kazanıyor. |

## Görsel kaynağı

iOS ikonu yerleşik ImageGen ile üretildi. Android simgesi ile Google Play tanıtım görseli de aynı araçla, oyundaki [acil durum çantası çizimi](../../../Assets/LearningApp/Resources/LearningApp/Art/item-emergency-bag.png) referans alınarak üretildi. Google Play ekran görüntüleri Android uygulamasından alındı.

<details>
<summary>Görsellerin üretim metinleri</summary>

**iOS uygulama ikonu**

> Use case: logo-brand. A single square iOS icon for Deprem Kahramanları, a playful illustrated Turkish earthquake-preparedness game set in Cyprus neighborhoods. Create a flat two-dimensional, carefully crafted mascot-free graphic logo with the spirit of a happy kids' game logo. A single chunky rounded capital D makes the primary emblem, squat and friendly, with a very soft almost gummy silhouette, apple-orange #FFB74F. In the large negative space inside the letter, a tiny cottage is suggested by ONE chunky turquoise roof shape and a single little cream arched doorway. Keep the D clearly legible and the house simplified to logo geometry, both combined into one playful mark. The letterform can lean just a few degrees to the right for character. Use smooth deliberately rounded ends and an approachable, very bold, moderately asymmetrical compact silhouette. The main mark should cover about 65% of the square width and height, centered optically, with generous clearance. The canvas behind is a uniform cheerful mid-to-deep royal blue #294CC4, edge-to-edge with square corners. Colors bright and warm but limited to blue, golden orange, pale cream and mint turquoise. The design must feel like a friendly educational game and read easily at 32 pixels. Flat graphic design with crisp hard color boundaries, no 3D, no rendered object, no drop shadows, no gradients, no textures, no fine outlines, no extra words, no additional text, no extra letters, no floating badges, no seismograph or medical motifs, no watermark, no frame or masking. One single finished icon, square.

**Android uygulama simgesi**

> Use case: logo-brand. Square, full-bleed, opaque 1024 × 1024 mobile game app icon for Deprem Kahramanları. Use the provided turquoise and sand-coloured emergency backpack game sprite as the identity reference. The same little backpack, with its single handle, curved flap, warm sand front pocket and two side pockets, shown in a friendly three-quarter front view, professionally lit and finely rendered like the game's soft matte 3D illustration. Center the complete backpack at roughly 69% of the canvas height, strong silhouette at small sizes. Solid deep indigo-blue full-bleed background inspired by #192169 with a gentle single soft highlight behind the subject. Edge-to-edge square canvas with square corners. No border, no words, no badges, no symbols, no UI, no watermarks. Keep the design recognizable at 48 pixels.

**Tanıtım görseli**

> Use case: ads-marketing. Wide, full-bleed landscape feature graphic for the Turkish family educational game Deprem Kahramanları. Target ratio exactly 1024:500, with all key text and objects well inside the central 80% (allow horizontal and vertical trimming). Deep indigo scene, subtle tone-on-tone terrain contour lines, with the distinctive softly lit turquoise prepared emergency backpack and sand-coloured pocket from the provided game sprite on the right, alongside a small rolled blanket, a handheld torch and a sealed water bottle, as in an emergency bag packing lesson. Soft rounded 3D in-game illustration, tangible matte surfaces, well separated silhouettes. On the left put only this game title, correctly spelled in crisp, large, bold, high-contrast white Turkish sans-serif across two lines: 'Deprem' and 'Kahramanları'. Text balanced with the bag and positioned away from the edges. No other words, symbols, third-party logos, badges, store logos, rank, feature claims, controls, injury or disaster scenes. A calm, inviting composition about getting ready together.

</details>
