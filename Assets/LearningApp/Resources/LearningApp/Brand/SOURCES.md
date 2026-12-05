# Uygulama logoları

## KTMMOB İMO görselleri

Bu klasör KTMMOB İnşaat Mühendisleri Odası'nın kullanıcı tarafından belirtilen kaynaklarını içerir. Türkiye TMMOB İnşaat Mühendisleri Odası kimliği değildir.

- `imo-logo-full.jpg`: https://www.ktimo.com.tr/assets/imo-logo-full-GO_4GFmx.jpg
- `imo-logo-square.png`: https://www.ktimo.com.tr/imo-logo-192.png
- Kurum sitesi: https://www.ktimo.com.tr/

Orijinal JPG ve kare PNG, HTTPS üzerinden sertifika doğrulaması açıkken indirildi ve değiştirilmedi. Tam iki dilli logo ders listesinin kurum bölümünde ve Hakkında ekranında kullanılır. Kaynak JPEG 400×80 pikseldir; daha yüksek çözünürlüklü kurumsal kaynak sağlanırsa aynı kaynak adıyla değiştirilebilir.

Ana sahnedeki açılışta amblemin beyaz çizgileri ve kurum adı, orijinal amblemin laciverti (`#192169`) üzerinde görünür. Amblemin ve yazıların yerleşimi `Deprem_App.unity` sahnesindedir.

### Şeffaf splash türevi — 13 Ekim 2026

`imo-logo-transparent.png`, `imo-logo-square.png` referans alınarak yerleşik `image_gen` ile üretilmiş şeffaf arka planlı türevdir. Açılış ve profil sayfasındaki iş birliği bölümü bu türevi kullanır.

Kullanılan prompt:

> Use case: background-extraction. Edit target: the provided existing official IMO institutional emblem. Create a clean high-resolution transparent PNG cutout of THIS SAME emblem for a Unity splash screen. Remove ONLY the exterior white square background around the navy blue rounded-rectangle emblem. Preserve the original emblem geometry, proportions, navy rounded outer contour, white inset outlined structural M shape, double-circle crest, and the exact dark blue digits "1960" inside the opaque white circle. The internal whites (M outline, circular crest) must remain opaque white. The navy blue fill must remain a uniform exact #192169. Transparent canvas everywhere outside the rounded navy emblem silhouette; no white corners, no white tile, no white card, no shadow, no rim, no glow, no new text. Keep the original mark recognizable and faithful; this is background removal and clean upscaling, not a redesign. Crisp antialiased edges, centered emblem filling approximately 86% of the image width with modest transparent margin. Use a square output around 1024x1024 with genuine alpha transparency.

## Deprem Kahramanları oyun logosu

Haritadaki [oyun logosu](../Art/ui-menu-logo.png), yerleşik ImageGen ile şeffaf PNG olarak üretildi. Harflerin yanındaki yeşil sırt çantası ilk bölümdeki acil durum çantasını temsil ediyor.

<details>
<summary>Üretim komutu</summary>

> Create the definitive title logo for a Turkish mobile adventure game for children, “Deprem Kahramanları”. The wordmark itself must read exactly two lines, in uppercase: “DEPREM” above “KAHRAMANLARI”. The last letter is a plain uppercase I. Make a single bespoke piece of bold, round hand lettering, as if a game title artist inked it for a sunny Mediterranean cartoon. Close-set but individually legible letters with open counters, friendly softened corners, subtly varied widths, straight-on view. Make DEPREM richly warm tangerine and KAHRAMANLARI warm ivory; join the two lines with a confident deep petrol-blue ink outline, a short deep-teal cel-shaded edge and a fine warm-white outer sticker keyline. Tuck just one small, recognisable leafy green emergency backpack to the left of DEPREM, above the beginning of the lower line. The backpack has a navy front pocket and a single golden zipper, drawn with the same bold ink. Keep the letters dominant, particularly the long second word. The pack and type should form a snug unified silhouette, no floating embellishments. A compact, approximately 1.8:1 composition, centered with modest clear margins. Balanced and optically aligned. Capture the craft of a hand-lettered cartoon game, readable in a mobile map at 230 pixels wide. Output one isolated wordmark on genuinely transparent background. No plaque, banner, shield, stars, checkmark, disaster imagery, extra lettering, mockup or background.

</details>

## Açılış, ders ve rehber çizimleri

Bu altı şeffaf görsel yerleşik ImageGen ile üretildi. Çanta ve eylem çizimlerinde yedinci oyundaki çanta alma sahnesi görsel referanstı. [Referans çizim](../FieldChoices/take-bag.png)

- [Önceki açılış için hazırlanan Kıbrıs evi ve zeytin ağacı eskizi](../../../Branding/imo-street-sketch.png)
- [Kapalı acil durum çantası](../FieldItems/item-emergency-bag.png)
- [Sınıf kapısına koşma](../FieldChoices/run-door.png)
- [Araçta bekleme](../FieldChoices/parked-car.png)
- [Dolabı sabitleme](../FieldChoices/secure-shelf.png)
- [Merdivenden sakin iniş](../FieldChoices/walk-stairs.png)

<details>
<summary>Üretim komutları</summary>

**Kıbrıs evi ve zeytin ağacı**

> Use case: storybook asset for the opening of a Turkish Cypriot earthquake-preparedness learning game. Create a single low, wide landscape vignette (roughly 2.4:1), a small civil engineer's field sketch of an inhabited Cypriot street. One low pale ochre stone house with green shutters and a terracotta tile roof, a second simple little shaded archway, one olive tree, a hint of a hill. A couple of fine pencil construction lines trail out into the blank edges like a working architectural sketch. Show a restrained graphite drawing with fine irregular strokes and sparse, translucent watercolour, sage green, warm limestone, muted terracotta and umber. It must feel like an actual architect drew this during a site visit, and relate to the tactile illustrated emergency kit objects of a children's educational book. Keep the broad silhouette horizontal, a quiet natural baseline. Big simple readable shapes, neither photoreal nor an isometric game map. Transparent background including between the leaves and around the irregular edges. Entire vignette within the canvas with comfortable transparent borders. No visible paper rectangle, horizon fill, square tile, lettering, emblems, watermarks, people, hazard or damage, blue sky or blue washes. This will be placed as a small supporting illustration below a separately typeset institutional emblem on an ivory page.

**Kapalı acil durum çantası**

> Illustrate ONLY the closed olive canvas emergency holdall pictured in the lower right of the reference, as an isolated object for the same illustrated field guide. It has a soft rounded rectangular body in moss and dark olive green, two warm brown webbing handles wrapping around from the base, a russet leather tab on a bronze zip along the curved top. Present it in a clear three-quarter side view, sitting upright, with both handles lifted in neat arcs. Children's field guide illustration hand painted in gouache and colored pencil, warm umber fine pencil outlines, tactile grain on the fabric, no glossy gradients, soft directional daylight. The entire bag, with a tight but generous transparent margin all around. Use a genuinely transparent background including the space inside and around the handles. No floor, person, hands, decorations, shadows outside the bag, symbols, lettering or labels. Keep the item legible at 64 pixels.

**Sınıf kapısına koşma**

> A single small isolated educational storybook vignette, in exactly the hand-drawn, watercolor, gouache and umber colored-pencil illustration style and limited muted earth palette of the reference. For a Turkish Cypriot earthquake preparedness field guide. Simple natural shapes and warm paper grain, exceptionally clear and recognizable at thumbnail scale. Genuine alpha transparency around the whole isolated scene, no full rectangle, no words, arrows, labels, border or lettering. Use the same child design as the reference, rust-red pullover and sage trousers. Show the child running towards an open wooden classroom door, one leg in mid-stride and hand extended to the door. Only the open door and its frame, child and subtle ground, no bag or window or stairs, no adult. The illustration depicts a possible wrong choice, no checkmarks or judgement.

**Araçta bekleme**

> A single small isolated educational storybook vignette, in exactly the hand-drawn, watercolor, gouache and umber colored-pencil illustration style and limited muted earth palette of the reference. For a Turkish Cypriot earthquake preparedness field guide. Simple natural shapes and warm paper grain, exceptionally clear and recognizable at thumbnail scale. Genuine alpha transparency around the whole isolated scene, no full rectangle, no words, arrows, labels, border or lettering. An adult driver staying in a safely parked muted ochre small passenger car on an open roadside away from buildings. Car at rest on the verge, front three-quarter side view with the front and driver-side visible, driver inside with seatbelt fastened, a tiny tuft of sage grass and warm earth grounding the wheels. No child outside, no damage or action, no guardrails, buildings, street posts or overhead cables, no emergency vehicle. Reference only for illustration style, not the subject: only the parked civilian car with its adult driver and very minimal ground.

**Dolabı sabitleme**

> Draw one isolated illustrated action vignette for the same Turkish earthquake preparedness field guide. The scene is before any earthquake: an adult in a muted sage shirt is securing a tall warm oak bookcase to the wall, using a screwdriver on a clearly visible small metal L bracket at the top side of the bookcase near the wall, with a few books on the shelves. The adult stands with stable footing, shown from the side or back. The cabinet is upright and still, no falling objects, no action tremors, no child near the furniture. Use the exact warm, tactile, colored-pencil and gouache storybook style of the reference, natural proportions and simple bold silhouettes that will read at 64 pixels. Compose only the bookcase, a hint of wall under the bracket and adult, vignette cropped naturally with transparent canvas around the outside. No lettering, arrows, check marks, symbols, gradients, backdrop or border; no door, no bag. Make this a genuinely alpha-transparent PNG.

**Merdivenden sakin iniş**

> A single small isolated hand-drawn field guide vignette, matching the exact Turkish Cypriot storybook, gouache and colored pencil technique in the reference. Same dark haired child in rust sweater, sage trousers and sturdy shoes WALKING down an ordinary staircase at a normal measured pace after an earthquake. In profile, one hand on a simple continuous olive green handrail, one foot on a lower step and the other planted on the next step above, upright and calm. A few pale stone stairs and the handrail are clearly shown. One adult calmly following a step behind at a comfortable distance if space allows. Minimal hint of indoor wall, soft ink outlines, muted clay/olive/umber pigments. No running or motion streaks, no bag, rubble, words, arrows, signage or other icons. Entire scene isolated on genuine transparent background, no rectangular backdrop or border, readable as an educational mobile thumbnail.

</details>
